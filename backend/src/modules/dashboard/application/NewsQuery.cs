using MyBackend.Modules.Dashboard.Contracts;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Application;

/// <summary>
/// Public read adapter exposing live Finnhub headlines to other modules
/// without leaking dashboard domain or infrastructure types.
/// </summary>
public sealed class NewsQuery : INewsQuery
{
    private readonly INewsProvider _news;

    public NewsQuery(INewsProvider news)
    {
        _news = news;
    }

    public async Task<IReadOnlyList<NewsHeadlineSummary>> GetLatestAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var items = await _news.GetHeadlinesAsync(Math.Clamp(take, 0, 50), cancellationToken);
        return items
            .Select(n => new NewsHeadlineSummary(n.Id, n.Title, n.Source, n.PublishedAt, n.Url))
            .ToList();
    }
}
