namespace MyBackend.Modules.Calendar.Contracts;

/// <summary>
/// Read model shared with other modules. It deliberately does not expose the
/// calendar domain, application or infrastructure types.
/// </summary>
public sealed record CalendarEventSummary(
    string Id,
    string Currency,
    string TitleEn,
    string TitleEs,
    string Impact,
    string? Forecast,
    DateTimeOffset StartsAtUtc);

/// <summary>
/// Public read contract of the calendar module. Other modules (for example the
/// dashboard ticker) depend on this interface only and never on calendar
/// internals. It can later be served by a remote adapter without changing
/// callers.
/// </summary>
public interface ICalendarQuery
{
    Task<IReadOnlyList<CalendarEventSummary>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CalendarEventSummary>> GetEventsInRangeAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? currency,
        CancellationToken cancellationToken);

    Task<CalendarEventSummary?> GetNextHighImpactAsync(CancellationToken cancellationToken);
}
