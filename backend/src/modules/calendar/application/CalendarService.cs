using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;

namespace MyBackend.Modules.Calendar.Application;

public sealed class CalendarService : ICalendarService
{
    public const string GlobalCurrency = "GLOBAL";

    private readonly IEconomicEventProvider _provider;
    private readonly TimeProvider _clock;

    public CalendarService(IEconomicEventProvider provider, TimeProvider clock)
    {
        _provider = provider;
        _clock = clock;
    }

    public async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        EconomicImpact? impact,
        string? currency,
        CancellationToken cancellationToken)
    {
        var events = await _provider.GetEventsAsync(cancellationToken);
        var normalizedCurrency = NormalizeCurrency(currency);

        return events
            .Where(item => item.StartsAtUtc >= fromUtc && item.StartsAtUtc <= toUtc)
            .Where(item => impact is null || item.Impact == impact)
            .Where(item =>
                normalizedCurrency is null ||
                string.Equals(item.Currency, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.StartsAtUtc)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<IReadOnlyList<CalendarDayCount>> GetDailyCountsAsync(
        DateOnly from,
        DateOnly to,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        var buckets = new Dictionary<DateOnly, (int Low, int Medium, int High)>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            buckets[date] = (0, 0, 0);
        }

        var events = await _provider.GetEventsAsync(cancellationToken);

        foreach (var item in events)
        {
            var local = TimeZoneInfo.ConvertTime(item.StartsAtUtc, timeZone);
            var date = DateOnly.FromDateTime(local.DateTime);
            if (!buckets.TryGetValue(date, out var counts))
            {
                continue;
            }

            counts = item.Impact switch
            {
                EconomicImpact.High => (counts.Low, counts.Medium, counts.High + 1),
                EconomicImpact.Medium => (counts.Low, counts.Medium + 1, counts.High),
                _ => (counts.Low + 1, counts.Medium, counts.High),
            };

            buckets[date] = counts;
        }

        return buckets
            .OrderBy(pair => pair.Key)
            .Select(pair => new CalendarDayCount(pair.Key, pair.Value.Low, pair.Value.Medium, pair.Value.High))
            .ToList();
    }

    public async Task<EconomicEvent?> GetNextHighImpactAsync(CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var events = await _provider.GetEventsAsync(cancellationToken);

        return events
            .Where(item => item.Impact == EconomicImpact.High && item.StartsAtUtc >= now)
            .OrderBy(item => item.StartsAtUtc)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    public static string? NormalizeCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        var value = currency.Trim().ToUpperInvariant();
        return value == GlobalCurrency ? GlobalCurrency : value;
    }
}
