using MyBackend.Modules.Dashboard.Domain;

namespace MyBackend.Modules.Dashboard.Api.Customer;

public sealed record BrokerStatusDto(
    string Status,
    string? BrokerName,
    string Message,
    bool NeedsAttention);

public sealed record SummaryResponse(
    string Today,
    string FirstName,
    string FullName,
    BrokerStatusDto Broker);

public sealed record NewsHeadlineDto(
    string Id,
    string Title,
    string Source,
    DateTimeOffset PublishedAt,
    string? Url);

public sealed record EconomicCalendarDto(
    string Id,
    string Currency,
    string Event,
    string? Forecast,
    DateTimeOffset Time);

public sealed record TickerResponse(
    IReadOnlyList<NewsHeadlineDto> News,
    IReadOnlyList<EconomicCalendarDto> Calendar,
    bool NewsAvailable,
    bool CalendarAvailable);

public sealed record FeedItemDto(
    string Id,
    string Type,
    string Title,
    string Subtitle,
    DateTimeOffset OccurredAt);

public sealed record FeedResponse(
    IReadOnlyList<FeedItemDto> Items,
    int Page,
    int PageSize,
    int Total,
    bool HasMore);

public sealed record UpcomingEventDto(
    string Id,
    string Date,
    IReadOnlyList<string> Tags,
    string Title,
    string StartTime,
    string Mode,
    string ActionLabel,
    string ActionUrl);

public sealed record UpcomingEventsResponse(IReadOnlyList<UpcomingEventDto> Events);

public static class DashboardMappings
{
    public static SummaryResponse ToResponse(this UserGreeting greeting) =>
        new(
            greeting.Today.ToString("yyyy-MM-dd"),
            greeting.FirstName,
            greeting.FullName,
            new BrokerStatusDto(
                ToWire(greeting.Broker.Status),
                greeting.Broker.BrokerName,
                greeting.Broker.Message,
                greeting.Broker.NeedsAttention));

    public static TickerResponse ToResponse(this DashboardTicker ticker) =>
        new(
            ticker.News
                .Select(item => new NewsHeadlineDto(
                    item.Id,
                    item.Title,
                    item.Source,
                    item.PublishedAt,
                    item.Url))
                .ToList(),
            ticker.Calendar
                .Select(item => new EconomicCalendarDto(
                    item.Id,
                    item.Currency,
                    item.Event,
                    item.Forecast,
                    item.Time))
                .ToList(),
            ticker.NewsAvailable,
            ticker.CalendarAvailable);

    public static FeedResponse ToResponse(this FeedPage page) =>
        new(
            page.Items
                .Select(item => new FeedItemDto(
                    item.Id,
                    ToWire(item.Type),
                    item.Title,
                    item.Subtitle,
                    item.OccurredAt))
                .ToList(),
            page.Page,
            page.PageSize,
            page.Total,
            page.HasMore);

    public static UpcomingEventsResponse ToResponse(this IReadOnlyList<UpcomingEvent> events) =>
        new(events
            .Select(item => new UpcomingEventDto(
                item.Id,
                item.Date.ToString("yyyy-MM-dd"),
                item.Tags,
                item.Title,
                item.StartTime.ToString("HH:mm"),
                ToWire(item.Mode),
                item.ActionLabel,
                item.ActionUrl))
            .ToList());

    private static string ToWire(BrokerVerificationStatus status) => status switch
    {
        BrokerVerificationStatus.Verified => "verified",
        BrokerVerificationStatus.Pending => "pending",
        BrokerVerificationStatus.Unverified => "unverified",
        _ => "unknown",
    };

    private static string ToWire(FeedItemType type) => type switch
    {
        FeedItemType.Calendar => "calendar",
        FeedItemType.Notification => "notification",
        _ => "notification",
    };

    private static string ToWire(EventMode mode) => mode switch
    {
        EventMode.Online => "online",
        EventMode.YouTube => "youtube",
        _ => "online",
    };
}

