namespace MyBackend.Modules.News.Domain.Ports;

public sealed record ExternalNewsItem(
    string SourceName,
    string SourceHandle,
    string? SourceAvatarUrl,
    string TitleEn,
    string? TitleEs,
    string? Summary,
    string Url,
    string? ImageUrl,
    DateTimeOffset PublishedAtUtc,
    string Category,
    IReadOnlyList<string> Tickers,
    string? ExternalId = null);

public interface INewsProvider
{
    Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken);
}
