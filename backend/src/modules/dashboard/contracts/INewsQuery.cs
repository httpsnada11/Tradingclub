namespace MyBackend.Modules.Dashboard.Contracts;

/// <summary>
/// Public read-only news headline model shared with other modules (e.g. AI context).
/// </summary>
public sealed record NewsHeadlineSummary(
    string Id,
    string Title,
    string Source,
    DateTimeOffset PublishedAtUtc,
    string? Url);

/// <summary>
/// Public read contract for live market news headlines.
/// </summary>
public interface INewsQuery
{
    Task<IReadOnlyList<NewsHeadlineSummary>> GetLatestAsync(
        int take,
        CancellationToken cancellationToken);
}
