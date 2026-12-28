using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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
    private readonly ICalendarTickerProvider _calendar;
    private readonly IFeedProvider _feed;
    private readonly IUpcomingEventsProvider _upcomingEvents;
    private readonly IEventBus _eventBus;
    private readonly TimeProvider _clock;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(
        IBrokerStatusProvider brokerStatus,
        INewsProvider news,
        ICalendarTickerProvider calendar,
        IFeedProvider feed,
        IUpcomingEventsProvider upcomingEvents,
        IEventBus eventBus,
        TimeProvider clock,
        ILogger<DashboardService>? logger = null)
    {
        _brokerStatus = brokerStatus;
        _news = news;
        _calendar = calendar;
        _feed = feed;
        _upcomingEvents = upcomingEvents;
        _eventBus = eventBus;
        _clock = clock;
        _logger = logger ?? NullLogger<DashboardService>.Instance;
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
        var newsTask = LoadSourceAsync(
            "news",
            token => _news.GetHeadlinesAsync(TickerTake, token),
            cancellationToken);
        var calendarTask = LoadSourceAsync(
            "calendar",
            token => _calendar.GetUpcomingAsync(TickerTake, token),
            cancellationToken);

        await Task.WhenAll(newsTask, calendarTask);

        var news = await newsTask;
        var calendar = await calendarTask;
        return new DashboardTicker(
            news.Rows,
            calendar.Rows,
            news.Available,
            calendar.Available);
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

    private async Task<TickerSourceResult<T>> LoadSourceAsync<T>(
        string source,
        Func<CancellationToken, Task<IReadOnlyList<T>>> loader,
        CancellationToken cancellationToken)
    {
        try
        {
            var rows = await loader(cancellationToken);
            return new TickerSourceResult<T>(rows, true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dashboard ticker source {TickerSource} is unavailable.", source);
            return new TickerSourceResult<T>(Array.Empty<T>(), false);
        }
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

    private sealed record TickerSourceResult<T>(IReadOnlyList<T> Rows, bool Available);
}
