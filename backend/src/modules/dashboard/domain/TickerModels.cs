namespace MyBackend.Modules.Dashboard.Domain;

public sealed record NewsHeadline(
    string Id,
    string Title,
    string Source,
    DateTimeOffset PublishedAt,
    string? Url);

public sealed record EconomicCalendarItem(
    string Id,
    string Currency,
    string Event,
    string? Forecast,
    DateTimeOffset Time);

public sealed record DashboardTicker(
    IReadOnlyList<NewsHeadline> News,
    IReadOnlyList<EconomicCalendarItem> Calendar,
    bool NewsAvailable = true,
    bool CalendarAvailable = true);
