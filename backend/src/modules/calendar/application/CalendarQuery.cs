using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

/// <summary>
/// Adapter that exposes the calendar module's public read contract by delegating
/// to the application service.
/// </summary>
public sealed class CalendarQuery : ICalendarQuery
{
    private const int MaxTake = 50;
    private static readonly TimeSpan UpcomingHorizon = TimeSpan.FromDays(30);

    private readonly ICalendarService _calendar;
    private readonly TimeProvider _clock;

    public CalendarQuery(ICalendarService calendar, TimeProvider clock)
    {
        _calendar = calendar;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CalendarEventSummary>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var safeTake = Math.Clamp(take, 0, MaxTake);
        if (safeTake == 0)
        {
            return Array.Empty<CalendarEventSummary>();
        }

        var now = _clock.GetUtcNow();
        var events = await _calendar.GetEventsAsync(
            now,
            now.Add(UpcomingHorizon),
            impact: null,
            currency: null,
            cancellationToken);

        return events
            .Take(safeTake)
            .Select(ToSummary)
            .ToList();
    }

    public async Task<IReadOnlyList<CalendarEventSummary>> GetEventsInRangeAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? currency,
        CancellationToken cancellationToken)
    {
        var events = await _calendar.GetEventsAsync(
            fromUtc.ToUniversalTime(),
            toUtc.ToUniversalTime(),
            impact: null,
            currency: string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            cancellationToken);

        return events
            .Select(ToSummary)
            .ToList();
    }

    public async Task<CalendarEventSummary?> GetNextHighImpactAsync(CancellationToken cancellationToken)
    {
        var next = await _calendar.GetNextHighImpactAsync(cancellationToken);
        return next is null ? null : ToSummary(next);
    }

    private static CalendarEventSummary ToSummary(EconomicEvent item) =>
        new(
            item.Id,
            item.Currency,
            item.Title.En,
            item.Title.Es,
            ToWire(item.Impact),
            item.Forecast,
            item.StartsAtUtc);

    public static string ToWire(EconomicImpact impact) => impact switch
    {
        EconomicImpact.High => "high",
        EconomicImpact.Medium => "medium",
        _ => "low",
    };
}
