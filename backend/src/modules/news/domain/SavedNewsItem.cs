namespace MyBackend.Modules.News.Domain;

public sealed class SavedNewsItem
{
    public string UserId { get; set; } = string.Empty;
    public Guid NewsItemId { get; set; }
    public DateTimeOffset SavedAtUtc { get; set; }
    public NewsItem? NewsItem { get; set; }
}
