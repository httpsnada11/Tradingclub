using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;
using MyBackend.Modules.News.Contracts;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Adapter that feeds the dashboard ticker from the news module's public
/// <see cref="INewsQuery"/> contract. Dashboard does not reference news internals.
/// </summary>
public sealed class NewsQueryTickerProvider : INewsProvider
{
    private readonly INewsQuery _news;

    public NewsQueryTickerProvider(INewsQuery news)
    {
        _news = news;
    }

    public async Task<IReadOnlyList<NewsHeadline>> GetHeadlinesAsync(int take, CancellationToken cancellationToken)
    {
        var items = await _news.LatestHeadlinesAsync(take, cancellationToken);
        return items
            .Select((item, index) => new NewsHeadline(
                $"news-{index + 1}",
                item.Title,
                item.SourceName,
                item.PublishedAtUtc,
                item.Url))
            .ToList();
    }
}
