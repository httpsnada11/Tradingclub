using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

public sealed record CalendarDayCount(DateOnly Date, int Low, int Medium, int High)
{
    public int Total => Low + Medium + High;
}

/// <summary>
/// Application use cases for the calendar module. The customer API and the
/// public <c>ICalendarQuery</c> contract both go through this service.
/// </summary>
public interface ICalendarService
{
    Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        EconomicImpact? impact,
        string? currency,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CalendarDayCount>> GetDailyCountsAsync(
        DateOnly from,
        DateOnly to,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken);

    Task<EconomicEvent?> GetNextHighImpactAsync(CancellationToken cancellationToken);
}
