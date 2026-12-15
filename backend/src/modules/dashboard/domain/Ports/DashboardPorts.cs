using MyBackend.Modules.Dashboard.Domain;

namespace MyBackend.Modules.Dashboard.Domain.Ports;

public interface IBrokerStatusProvider
{
    Task<BrokerStatus> GetStatusAsync(string userId, CancellationToken cancellationToken);
}

public interface INewsProvider
{
    Task<IReadOnlyList<NewsHeadline>> GetHeadlinesAsync(int take, CancellationToken cancellationToken);
}

public interface IFeedProvider
{
    Task<FeedPage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
}

public interface IUpcomingEventsProvider
{
    Task<IReadOnlyList<UpcomingEvent>> GetUpcomingAsync(int take, CancellationToken cancellationToken);
}

/// <summary>
/// Ticker-facing view of the economic calendar. The dashboard owns this port; its
/// infrastructure adapter is the only dashboard code that knows about the
/// calendar module's public <c>ICalendarQuery</c> contract.
/// </summary>
public interface ICalendarTickerProvider
{
    Task<IReadOnlyList<EconomicCalendarItem>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken);
}
