using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;
using MyBackend.Shared.Events;

namespace MyBackend.Modules.Dashboard.Application;

public sealed class DashboardService : IDashboardService
{
    private const int TickerTake = 8;
    private const int UpcomingEventsTake = 5;
    private const int MaxFeedPageSize = 50;

    private readonly IBrokerStatusProvider _brokerStatus;
    private readonly INewsProvider _news;
    private readonly IEconomicCalendarProvider _economicCalendar;
    private readonly IFeedProvider _feed;
    private readonly IUpcomingEventsProvider _upcomingEvents;
    private readonly IEventBus _eventBus;
    private readonly TimeProvider _clock;

    public DashboardService(
        IBrokerStatusProvider brokerStatus,
        INewsProvider news,
        IEconomicCalendarProvider economicCalendar,
        IFeedProvider feed,
        IUpcomingEventsProvider upcomingEvents,
        IEventBus eventBus,
        TimeProvider clock)
    {
        _brokerStatus = brokerStatus;
        _news = news;
        _economicCalendar = economicCalendar;
        _feed = feed;
        _upcomingEvents = upcomingEvents;
        _eventBus = eventBus;
        _clock = clock;
    }

    public async Task<UserGreeting> GetSummaryAsync(
        string userId,
        string displayName,
        CancellationToken cancellationToken)
    {
        var brokerTask = _brokerStatus.GetStatusAsync(userId, cancellationToken);
        await _eventBus.PublishAsync(new DashboardViewedEvent(userId), cancellationToken);
        var broker = await brokerTask;

        var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        return new UserGreeting(today, FirstName(displayName), displayName, broker);
    }

    public async Task<DashboardTicker> GetTickerAsync(CancellationToken cancellationToken)
    {
        var newsTask = _news.GetHeadlinesAsync(TickerTake, cancellationToken);
        var calendarTask = _economicCalendar.GetUpcomingAsync(TickerTake, cancellationToken);

        await Task.WhenAll(newsTask, calendarTask);

        return new DashboardTicker(await newsTask, await calendarTask);
    }

    public Task<FeedPage> GetFeedAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, MaxFeedPageSize);
        return _feed.GetPageAsync(safePage, safeSize, cancellationToken);
    }

    public Task<IReadOnlyList<UpcomingEvent>> GetUpcomingEventsAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var safeTake = Math.Clamp(take, 1, UpcomingEventsTake);
        return _upcomingEvents.GetUpcomingAsync(safeTake, cancellationToken);
    }

    private static string FirstName(string displayName)
    {
        var name = displayName.Trim();
        if (name.Length == 0)
        {
            return "Trader";
        }

        var space = name.IndexOf(' ');
        return space > 0 ? name[..space] : name;
    }
}
