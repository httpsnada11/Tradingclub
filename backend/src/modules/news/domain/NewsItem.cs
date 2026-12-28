namespace MyBackend.Modules.News.Domain;

public sealed class NewsItem
{
    public Guid Id { get; set; }
    public Guid SourceId { get; set; }
    public NewsSource? Source { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string? TitleEs { get; set; }
    public string? Summary { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public DateTimeOffset PublishedAtUtc { get; set; }
    public string Category { get; set; } = string.Empty;
    public string[] Tickers { get; set; } = Array.Empty<string>();
    public string UrlHash { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
}
