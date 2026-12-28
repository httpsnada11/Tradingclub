using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Composes the dashboard "What's New" feed strictly from real economic calendar
/// events and live Finnhub news headlines. Zero fabricated items.
/// </summary>
public sealed class LiveFeedProvider : IFeedProvider
{
    private readonly ICalendarTickerProvider _calendar;
    private readonly INewsProvider _news;

    public LiveFeedProvider(ICalendarTickerProvider calendar, INewsProvider news)
    {
        _calendar = calendar;
        _news = news;
    }

    public async Task<FeedPage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 50);

        var calendarTask = _calendar.GetUpcomingAsync(25, cancellationToken);
        var newsTask = _news.GetHeadlinesAsync(25, cancellationToken);
        await Task.WhenAll(calendarTask, newsTask);

        var calendarItems = (await calendarTask).Select(item =>
            new FeedItem(
                $"cal-{item.Id}",
                FeedItemType.Calendar,
                $"{item.Currency} · {item.Event}",
                string.IsNullOrWhiteSpace(item.Forecast)
                    ? "Scheduled economic release"
                    : $"Forecast: {item.Forecast}",
                item.Time));

        var newsItems = (await newsTask).Select(item =>
            new FeedItem(
                $"news-{item.Id}",
                FeedItemType.Notification,
                item.Title,
                item.Source,
                item.PublishedAt));

        var all = calendarItems
            .Concat(newsItems)
            .OrderByDescending(item => item.OccurredAt)
            .ToList();

        var pageItems = all
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToList();

        return new FeedPage(pageItems, safePage, safeSize, all.Count);
    }
}
