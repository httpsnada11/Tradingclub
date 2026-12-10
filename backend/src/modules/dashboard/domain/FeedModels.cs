namespace MyBackend.Modules.Dashboard.Domain;

public enum FeedItemType
{
    Calendar,
    Notification,
}

public sealed record FeedItem(
    string Id,
    FeedItemType Type,
    string Title,
    string Subtitle,
    DateTimeOffset OccurredAt);

public sealed record FeedPage(
    IReadOnlyList<FeedItem> Items,
    int Page,
    int PageSize,
    int Total)
{
    public bool HasMore => Page * PageSize < Total;
}
