namespace MyBackend.Modules.News.Contracts;

public sealed record NewsHeadlineSummary(
    string Title,
    string SourceName,
    string Url,
    DateTimeOffset PublishedAtUtc);

/// <summary>
/// Public read contract of the news module. Other modules depend on this only
/// and never on news internals.
/// </summary>
public interface INewsQuery
{
    Task<IReadOnlyList<NewsHeadlineSummary>> LatestHeadlinesAsync(int count, CancellationToken cancellationToken);
}
