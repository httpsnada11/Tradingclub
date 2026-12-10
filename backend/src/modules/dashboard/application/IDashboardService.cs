using MyBackend.Modules.Dashboard.Domain;

namespace MyBackend.Modules.Dashboard.Application;

public interface IDashboardService
{
    Task<UserGreeting> GetSummaryAsync(string userId, string displayName, CancellationToken cancellationToken);

    Task<DashboardTicker> GetTickerAsync(CancellationToken cancellationToken);

    Task<FeedPage> GetFeedAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<UpcomingEvent>> GetUpcomingEventsAsync(int take, CancellationToken cancellationToken);
}
