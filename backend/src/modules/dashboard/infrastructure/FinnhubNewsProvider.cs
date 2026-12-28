using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Live market news provider backed by Finnhub (/api/v1/news).
/// Reads News:Finnhub:ApiKey from configuration / user-secrets.
/// Returns an empty list if unconfigured or unreachable — never emits mock headlines.
/// </summary>
public sealed class FinnhubNewsProvider : INewsProvider
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FinnhubNewsProvider> _logger;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private DateTimeOffset _cachedAt = DateTimeOffset.MinValue;
    private IReadOnlyList<NewsHeadline> _cachedItems = Array.Empty<NewsHeadline>();

    public FinnhubNewsProvider(
        HttpClient http,
        IConfiguration configuration,
        ILogger<FinnhubNewsProvider> logger,
        TimeProvider clock)
    {
        _http = http;
        _configuration = configuration;
        _logger = logger;
        _clock = clock;
    }

    public async Task<IReadOnlyList<NewsHeadline>> GetHeadlinesAsync(
        int take,
        CancellationToken cancellationToken)
    {
        if (take <= 0)
        {
            return Array.Empty<NewsHeadline>();
        }

        var apiKey = _configuration["News:Finnhub:ApiKey"]?.Trim();
        if (string.IsNullOrEmpty(apiKey))
        {
            return Array.Empty<NewsHeadline>();
        }

        var now = _clock.GetUtcNow();
        if (_cachedItems.Count > 0 && now - _cachedAt < CacheDuration)
        {
            return _cachedItems.Take(take).ToList();
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            now = _clock.GetUtcNow();
            if (_cachedItems.Count > 0 && now - _cachedAt < CacheDuration)
            {
                return _cachedItems.Take(take).ToList();
            }

            var merged = new List<NewsHeadline>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var category in new[] { "forex", "general" })
            {
                try
                {
                    var url = $"https://finnhub.io/api/v1/news?category={category}&token={Uri.EscapeDataString(apiKey)}";
                    using var response = await _http.GetAsync(url, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Finnhub {Category} news returned HTTP {Status}", category, (int)response.StatusCode);
                        continue;
                    }

                    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                    if (doc.RootElement.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var headline = el.TryGetProperty("headline", out var h) ? h.GetString()?.Trim() : null;
                        if (string.IsNullOrWhiteSpace(headline))
                        {
                            continue;
                        }

                        var rawId = el.TryGetProperty("id", out var idEl) ? idEl.ToString() : $"{category}-{merged.Count}";
                        var id = $"finnhub-{rawId}";
                        if (!seenIds.Add(id))
                        {
                            continue;
                        }

                        var source = el.TryGetProperty("source", out var s) && !string.IsNullOrWhiteSpace(s.GetString())
                            ? s.GetString()!.Trim()
                            : "Finnhub";
                        var unixSec = el.TryGetProperty("datetime", out var dt) && dt.TryGetInt64(out var parsedSec)
                            ? parsedSec
                            : now.ToUnixTimeSeconds();
                        var articleUrl = el.TryGetProperty("url", out var u) ? u.GetString()?.Trim() : null;

                        merged.Add(new NewsHeadline(
                            id,
                            headline,
                            source,
                            DateTimeOffset.FromUnixTimeSeconds(unixSec),
                            string.IsNullOrWhiteSpace(articleUrl) ? null : articleUrl));
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Failed to fetch Finnhub {Category} news", category);
                }
            }

            if (merged.Count > 0)
            {
                _cachedItems = merged
                    .OrderByDescending(item => item.PublishedAt)
                    .Take(50)
                    .ToList();
                _cachedAt = now;
            }

            return _cachedItems.Take(take).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }
}
