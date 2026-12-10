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

public interface IEconomicCalendarProvider
{
    Task<IReadOnlyList<EconomicCalendarItem>> GetUpcomingAsync(int take, CancellationToken cancellationToken);
}

public interface IFeedProvider
{
    Task<FeedPage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
}

public interface IUpcomingEventsProvider
{
    Task<IReadOnlyList<UpcomingEvent>> GetUpcomingAsync(int take, CancellationToken cancellationToken);
}
