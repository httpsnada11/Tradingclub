using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Reads real upcoming meetings via Zoom Server-to-Server OAuth using Zoom:* user-secrets.
/// Returns an empty list if unconfigured, unauthorized, or no upcoming meetings exist — zero mock events.
/// </summary>
public sealed class ZoomUpcomingEventsProvider : IUpcomingEventsProvider
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ZoomUpcomingEventsProvider> _logger;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private DateTimeOffset _cachedAt = DateTimeOffset.MinValue;
    private IReadOnlyList<UpcomingEvent> _cachedEvents = Array.Empty<UpcomingEvent>();

    public ZoomUpcomingEventsProvider(
        HttpClient http,
        IConfiguration configuration,
        ILogger<ZoomUpcomingEventsProvider> logger,
        TimeProvider clock)
    {
        _http = http;
        _configuration = configuration;
        _logger = logger;
        _clock = clock;
    }

    public async Task<IReadOnlyList<UpcomingEvent>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken)
    {
        if (take <= 0)
        {
            return Array.Empty<UpcomingEvent>();
        }

        var accountId = _configuration["Zoom:AccountId"]?.Trim();
        var clientId = _configuration["Zoom:ClientId"]?.Trim();
        var clientSecret = _configuration["Zoom:ClientSecret"]?.Trim();
        if (string.IsNullOrEmpty(accountId)
            || string.IsNullOrEmpty(clientId)
            || string.IsNullOrEmpty(clientSecret))
        {
            return Array.Empty<UpcomingEvent>();
        }

        var now = _clock.GetUtcNow();
        if (now - _cachedAt < CacheDuration)
        {
            return _cachedEvents.Take(take).ToList();
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            now = _clock.GetUtcNow();
            if (now - _cachedAt < CacheDuration)
            {
                return _cachedEvents.Take(take).ToList();
            }

            try
            {
                var basic = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{clientId}:{clientSecret}"));
                using var tokenReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"https://zoom.us/oauth/token?grant_type=account_credentials&account_id={Uri.EscapeDataString(accountId)}");
                tokenReq.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

                using var tokenRes = await _http.SendAsync(tokenReq, cancellationToken);
                if (!tokenRes.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Zoom OAuth unavailable (HTTP {Status}); returning no upcoming events.", (int)tokenRes.StatusCode);
                    _cachedEvents = Array.Empty<UpcomingEvent>();
                    _cachedAt = now;
                    return Array.Empty<UpcomingEvent>();
                }

                using var tokenDoc = await JsonDocument.ParseAsync(
                    await tokenRes.Content.ReadAsStreamAsync(cancellationToken),
                    cancellationToken: cancellationToken);
                var accessToken = tokenDoc.RootElement.TryGetProperty("access_token", out var at)
                    ? at.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    _cachedEvents = Array.Empty<UpcomingEvent>();
                    _cachedAt = now;
                    return Array.Empty<UpcomingEvent>();
                }

                using var meetingsReq = new HttpRequestMessage(
                    HttpMethod.Get,
                    "https://api.zoom.us/v2/users/me/meetings?type=upcoming&page_size=20");
                meetingsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                using var meetingsRes = await _http.SendAsync(meetingsReq, cancellationToken);
                if (!meetingsRes.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Zoom meetings API returned HTTP {Status}; returning empty list.", (int)meetingsRes.StatusCode);
                    _cachedEvents = Array.Empty<UpcomingEvent>();
                    _cachedAt = now;
                    return Array.Empty<UpcomingEvent>();
                }

                using var doc = await JsonDocument.ParseAsync(
                    await meetingsRes.Content.ReadAsStreamAsync(cancellationToken),
                    cancellationToken: cancellationToken);
                var items = new List<UpcomingEvent>();
                if (doc.RootElement.TryGetProperty("meetings", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var m in arr.EnumerateArray())
                    {
                        var id = m.TryGetProperty("id", out var idEl) ? idEl.ToString() : Guid.NewGuid().ToString("N");
                        var topic = m.TryGetProperty("topic", out var t) ? t.GetString()?.Trim() : null;
                        var joinUrl = m.TryGetProperty("join_url", out var ju) ? ju.GetString()?.Trim() : null;
                        if (string.IsNullOrWhiteSpace(topic) || string.IsNullOrWhiteSpace(joinUrl))
                        {
                            continue;
                        }

                        if (!m.TryGetProperty("start_time", out var st)
                            || !DateTimeOffset.TryParse(st.GetString(), out var startsAt))
                        {
                            continue;
                        }

                        var local = startsAt.ToLocalTime();
                        items.Add(new UpcomingEvent(
                            $"zoom-{id}",
                            DateOnly.FromDateTime(local.DateTime),
                            new[] { "Zoom", "Live" },
                            topic,
                            TimeOnly.FromDateTime(local.DateTime),
                            EventMode.Online,
                            "Join",
                            joinUrl));
                    }
                }

                _cachedEvents = items.OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToList();
                _cachedAt = now;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to query upcoming Zoom meetings");
                _cachedEvents = Array.Empty<UpcomingEvent>();
                _cachedAt = now;
            }

            return _cachedEvents.Take(take).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }
}
