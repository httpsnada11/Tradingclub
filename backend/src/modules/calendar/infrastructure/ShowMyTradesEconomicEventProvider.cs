using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;

namespace MyBackend.Modules.Calendar.Infrastructure;

/// <summary>
/// Live public economic calendar provider backed by https://showmytrades.com/api/public/calendar/v1.
/// Caches responses for CacheMinutes (default 15) and sends ETag / If-None-Match headers.
/// </summary>
public sealed class ShowMyTradesEconomicEventProvider : IEconomicEventProvider
{
    private readonly HttpClient _http;
    private readonly CalendarOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ShowMyTradesEconomicEventProvider> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IReadOnlyList<EconomicEvent> _cachedEvents = Array.Empty<EconomicEvent>();
    private DateTimeOffset _expiresAtUtc = DateTimeOffset.MinValue;
    private string? _etag;

    public ShowMyTradesEconomicEventProvider(
        HttpClient http,
        IOptions<CalendarOptions> options,
        TimeProvider timeProvider,
        ILogger<ShowMyTradesEconomicEventProvider> logger)
    {
        _http = http;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        if (_cachedEvents.Count > 0 && now < _expiresAtUtc)
        {
            return _cachedEvents;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            now = _timeProvider.GetUtcNow();
            if (_cachedEvents.Count > 0 && now < _expiresAtUtc)
            {
                return _cachedEvents;
            }

            var cfg = _options.ShowMyTrades;
            var days = Math.Clamp(cfg.Days, 1, 30);
            var url = $"{cfg.BaseUrl.TrimEnd('?')}" +
                      $"?currency={Uri.EscapeDataString(cfg.Currencies)}" +
                      $"&impact={Uri.EscapeDataString(cfg.Impact)}" +
                      $"&days={days}&format=json";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrWhiteSpace(_etag))
            {
                request.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(_etag));
            }

            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotModified && _cachedEvents.Count > 0)
            {
                _expiresAtUtc = now.AddMinutes(Math.Max(1, cfg.CacheMinutes));
                return _cachedEvents;
            }

            response.EnsureSuccessStatusCode();
            if (response.Headers.ETag is not null)
            {
                _etag = response.Headers.ETag.Tag;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<ShowMyTradesResponse>(
                stream,
                cancellationToken: cancellationToken);

            var events = new List<EconomicEvent>();
            if (payload?.Events is not null)
            {
                foreach (var item in payload.Events)
                {
                    if (!DateTimeOffset.TryParse(item.Time, out var startsAt))
                    {
                        continue;
                    }

                    var title = string.IsNullOrWhiteSpace(item.Title) ? "Economic Release" : item.Title.Trim();
                    var impact = MapImpact(item.Impact);
                    events.Add(new EconomicEvent(
                        Id: string.IsNullOrWhiteSpace(item.Id) ? $"{item.Currency}-{item.Ts}" : item.Id,
                        StartsAtUtc: startsAt.ToUniversalTime(),
                        Currency: (item.Currency ?? "USD").Trim().ToUpperInvariant(),
                        Country: (item.Currency ?? "GLOBAL").Trim().ToUpperInvariant(),
                        Title: new LocalizedText(title, title),
                        Impact: impact,
                        Forecast: NullIfBlank(item.Forecast),
                        Previous: NullIfBlank(item.Previous),
                        Actual: NullIfBlank(item.Actual),
                        Unit: null,
                        ActualOutcome: CalendarActualOutcome.None,
                        Period: NullIfBlank(item.Period)));
                }
            }

            _cachedEvents = events;
            _expiresAtUtc = now.AddMinutes(Math.Max(1, cfg.CacheMinutes));
            return _cachedEvents;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch live economic calendar from ShowMyTrades; returning cached snapshot ({Count} events).", _cachedEvents.Count);
            return _cachedEvents;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static EconomicImpact MapImpact(string? impact) =>
        (impact ?? "").Trim().ToLowerInvariant() switch
        {
            "high" => EconomicImpact.High,
            "medium" => EconomicImpact.Medium,
            _ => EconomicImpact.Low
        };

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class ShowMyTradesResponse
    {
        [JsonPropertyName("events")]
        public List<ShowMyTradesEventItem>? Events { get; set; }
    }

    private sealed class ShowMyTradesEventItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("ts")]
        public long Ts { get; set; }

        [JsonPropertyName("time")]
        public string? Time { get; set; }

        [JsonPropertyName("currency")]
        public string? Currency { get; set; }

        [JsonPropertyName("impact")]
        public string? Impact { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("forecast")]
        public string? Forecast { get; set; }

        [JsonPropertyName("previous")]
        public string? Previous { get; set; }

        [JsonPropertyName("actual")]
        public string? Actual { get; set; }

        [JsonPropertyName("period")]
        public string? Period { get; set; }
    }
}
