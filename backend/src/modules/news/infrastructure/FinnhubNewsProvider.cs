using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Infrastructure;

public sealed class FinnhubNewsProvider : INewsProvider
{
    internal const string HttpClientName = "News.Finnhub";
    private static readonly Regex TagRegex = new("<[^>]+>", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<NewsOptions> _options;
    private readonly ILogger<FinnhubNewsProvider> _logger;
    private readonly TimeProvider _clock;
    private readonly ConcurrentDictionary<string, long> _lastIds = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _rateLimitUntilUtc;
    private int _missingApiKeyWarned;

    public FinnhubNewsProvider(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<NewsOptions> options,
        ILogger<FinnhubNewsProvider> logger,
        TimeProvider clock)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
        _clock = clock;
    }

    public async Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = _options.CurrentValue.Finnhub;
        if (string.IsNullOrWhiteSpace(config.ApiKey))
        {
            if (Interlocked.Exchange(ref _missingApiKeyWarned, 1) == 0)
            {
                _logger.LogWarning(
                    "News provider 'Finnhub' is selected but News:Finnhub:ApiKey is empty; no news will be fetched until it is configured.");
            }

            return Array.Empty<ExternalNewsItem>();
        }

        var now = _clock.GetUtcNow();
        if (_rateLimitUntilUtc > now)
        {
            _logger.LogWarning("Finnhub news polling is backing off until {UntilUtc} due to a previous rate limit.", _rateLimitUntilUtc);
            return Array.Empty<ExternalNewsItem>();
        }

        var categories = (config.Categories ?? [])
            .Select(c => (c ?? string.Empty).Trim().ToLowerInvariant())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (categories.Length == 0)
            categories = ["general", "forex", "crypto"];

        var results = new List<ExternalNewsItem>();
        foreach (var category in categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var items = await FetchCategoryAsync(category, config, cancellationToken);
                results.AddRange(items);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Finnhub news fetch failed for category {Category}.", category);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Finnhub news request timed out for category {Category}.", category);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Finnhub news response parsing failed for category {Category}.", category);
            }
        }

        return results;
    }

    private async Task<IReadOnlyList<ExternalNewsItem>> FetchCategoryAsync(
        string category,
        FinnhubNewsOptions config,
        CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        var url = BuildUrl(category, config, _lastIds.TryGetValue(category, out var minId) ? minId : null);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("X-Finnhub-Token", config.ApiKey.Trim());
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == (HttpStatusCode)429)
        {
            var retryAfter = GetRetryAfter(response) ?? TimeSpan.FromSeconds(Math.Max(30, _options.CurrentValue.SyncIntervalSeconds));
            _rateLimitUntilUtc = _clock.GetUtcNow().Add(retryAfter);
            _logger.LogWarning("Finnhub news rate limited for category {Category}. StatusCode={StatusCode}. Backing off until {UntilUtc}.",
                category, (int)response.StatusCode, _rateLimitUntilUtc);
            return Array.Empty<ExternalNewsItem>();
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _logger.LogWarning("Finnhub news request was rejected for category {Category}. StatusCode={StatusCode}.", category, (int)response.StatusCode);
            return Array.Empty<ExternalNewsItem>();
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Finnhub news request failed for category {Category}. StatusCode={StatusCode}.", category, (int)response.StatusCode);
            return Array.Empty<ExternalNewsItem>();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var bytes = await ReadCappedAsync(stream, config.MaxResponseBytes, cancellationToken);
        using var doc = JsonDocument.Parse(bytes);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            _logger.LogWarning("Finnhub news response for category {Category} was not a JSON array.", category);
            return Array.Empty<ExternalNewsItem>();
        }

        var mapped = new List<ExternalNewsItem>();
        long maxId = _lastIds.TryGetValue(category, out var existing) ? existing : 0;
        foreach (var element in doc.RootElement.EnumerateArray())
        {
            if (TryMap(element, category, out var item, out var id))
            {
                mapped.Add(item);
                if (id > maxId) maxId = id;
            }
        }

        if (maxId > 0)
            _lastIds.AddOrUpdate(category, maxId, (_, current) => Math.Max(current, maxId));

        return mapped;
    }

    public static string BuildUrl(string category, FinnhubNewsOptions config, long? minId)
    {
        var baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl) ? "https://finnhub.io/api/v1/" : config.BaseUrl.Trim();
        if (!baseUrl.EndsWith('/')) baseUrl += "/";
        var query = $"news?category={Uri.EscapeDataString(category)}";
        if (minId.HasValue && minId.Value > 0)
            query += $"&minId={minId.Value.ToString(CultureInfo.InvariantCulture)}";
        return new Uri(new Uri(baseUrl, UriKind.Absolute), query).ToString();
    }

    public static bool TryMap(JsonElement element, string requestedCategory, out ExternalNewsItem item, out long id)
    {
        item = default!;
        id = 0;
        if (element.ValueKind != JsonValueKind.Object) return false;

        id = element.TryGetProperty("id", out var idProp) && idProp.TryGetInt64(out var parsedId) ? parsedId : 0;
        var headline = GetString(element, "headline");
        var url = GetString(element, "url");
        var source = GetString(element, "source");
        var unixSeconds = element.TryGetProperty("datetime", out var dtProp) && dtProp.TryGetInt64(out var dt) ? dt : 0;
        if (string.IsNullOrWhiteSpace(headline) || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(source) || unixSeconds <= 0)
            return false;
        if (!NewsUrl.IsSafeHttpUrl(url)) return false;

        var summary = CleanSummary(GetString(element, "summary"));
        var imageUrl = GetString(element, "image");
        if (!NewsUrl.IsSafeHttpsUrl(imageUrl)) imageUrl = null;

        var category = MapCategory(GetString(element, "category"), requestedCategory);
        var tickers = ParseTickers(GetString(element, "related"));
        var publishedAtUtc = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToUniversalTime();
        var sourceHandle = Slugify(source);

        item = new ExternalNewsItem(
            SourceName: source.Trim(),
            SourceHandle: sourceHandle,
            SourceAvatarUrl: null,
            TitleEn: headline.Trim(),
            TitleEs: null,
            Summary: summary,
            Url: NewsUrl.Canonicalize(url),
            ImageUrl: imageUrl,
            PublishedAtUtc: publishedAtUtc,
            Category: category,
            Tickers: tickers,
            ExternalId: id > 0 ? id.ToString(CultureInfo.InvariantCulture) : null);
        return true;
    }

    public static string MapCategory(string? providerCategory, string requestedCategory)
    {
        var value = string.IsNullOrWhiteSpace(providerCategory) ? requestedCategory : providerCategory.Trim().ToLowerInvariant();
        return value switch
        {
            "general" => "markets",
            "merger" => "markets",
            "forex" => "forex",
            "crypto" => "crypto",
            _ => requestedCategory switch
            {
                "forex" => "forex",
                "crypto" => "crypto",
                _ => "markets"
            }
        };
    }

    public static IReadOnlyList<string> ParseTickers(string? related)
    {
        if (string.IsNullOrWhiteSpace(related)) return Array.Empty<string>();
        return related
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.Trim().ToUpperInvariant())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();
    }

    public static string? CleanSummary(string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary)) return null;
        var text = WebUtility.HtmlDecode(summary);
        text = TagRegex.Replace(text, string.Empty);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        if (text.Length == 0) return null;
        if (text.Length <= 280) return text;
        return text[..280].TrimEnd();
    }

    public static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var sb = new StringBuilder(lower.Length);
        var prevDash = false;
        foreach (var ch in lower)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                prevDash = false;
            }
            else if (!prevDash)
            {
                sb.Append('-');
                prevDash = true;
            }
        }
        var slug = sb.ToString().Trim('-');
        return slug.Length == 0 ? "source" : slug;
    }

    private static async Task<byte[]> ReadCappedAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(maxBytes, 64 * 1024, 10 * 1024 * 1024);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > limit)
                throw new HttpRequestException($"Finnhub news response exceeded {limit} bytes.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static TimeSpan? GetRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
            return delta;
        if (response.Headers.RetryAfter?.Date is { } date)
        {
            var deltaFromDate = date - DateTimeOffset.UtcNow;
            if (deltaFromDate > TimeSpan.Zero) return deltaFromDate;
        }
        return null;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            _ => null
        };
    }
}
