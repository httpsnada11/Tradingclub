using MyBackend.Modules.Calendar;
using MyBackend.Modules.Dashboard.Application;
using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;
using MyBackend.Shared.Events;
using Xunit;

namespace MyBackend.Tests;

public class DashboardServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetSummary_returns_first_name_date_and_broker_status()
    {
        var service = CreateService();

        var greeting = await service.GetSummaryAsync("user-1", "Jordan Avery", CancellationToken.None);

        Assert.Equal("Jordan", greeting.FirstName);
        Assert.Equal("Jordan Avery", greeting.FullName);
        Assert.Equal(new DateOnly(2026, 12, 10), greeting.Today);
        Assert.Equal(BrokerVerificationStatus.Pending, greeting.Broker.Status);
        Assert.True(greeting.Broker.NeedsAttention);
    }

    [Fact]
    public async Task GetSummary_falls_back_to_trader_when_name_is_empty()
    {
        var service = CreateService();

        var greeting = await service.GetSummaryAsync("user-1", "   ", CancellationToken.None);

        Assert.Equal("Trader", greeting.FirstName);
    }

    [Fact]
    public async Task GetSummary_publishes_dashboard_viewed_event()
    {
        var bus = new InProcessEventBus();
        DashboardViewedEvent? received = null;
        using var subscription = bus.Subscribe<DashboardViewedEvent>((@event, _) =>
        {
            received = @event;
            return ValueTask.CompletedTask;
        });

        var service = CreateService(bus);

        await service.GetSummaryAsync("user-42", "Avery Stone", CancellationToken.None);

        Assert.NotNull(received);
        Assert.Equal("user-42", received!.UserId);
    }

    [Fact]
    public async Task GetTicker_combines_news_and_calendar()
    {
        var service = CreateService();

        var ticker = await service.GetTickerAsync(CancellationToken.None);

        Assert.Single(ticker.News);
        Assert.Single(ticker.Calendar);
    }

    [Fact]
    public async Task GetFeed_clamps_invalid_pagination()
    {
        var feed = new RecordingFeedProvider();
        var service = CreateService(feed: feed);

        await service.GetFeedAsync(page: 0, pageSize: 500, CancellationToken.None);

        Assert.Equal(1, feed.LastPage);
        Assert.Equal(50, feed.LastPageSize);
    }

    [Fact]
    public async Task GetUpcomingEvents_requests_at_most_five()
    {
        var events = new RecordingEventsProvider();
        var service = CreateService(events: events);

        await service.GetUpcomingEventsAsync(take: 20, CancellationToken.None);

        Assert.Equal(5, events.LastTake);
    }

    private static DashboardService CreateService(
        IEventBus? bus = null,
        IFeedProvider? feed = null,
        IUpcomingEventsProvider? events = null)
    {
        return new DashboardService(
            new StubBrokerStatusProvider(),
            new StubNewsProvider(),
            new StubCalendarFeed(),
            feed ?? new RecordingFeedProvider(),
            events ?? new RecordingEventsProvider(),
            bus ?? new InProcessEventBus(),
            new FixedTimeProvider(Now));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class StubBrokerStatusProvider : IBrokerStatusProvider
    {
        public Task<BrokerStatus> GetStatusAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(new BrokerStatus(BrokerVerificationStatus.Pending, "XM Markets", "Pending."));
    }

    private sealed class StubNewsProvider : INewsProvider
    {
        public Task<IReadOnlyList<NewsHeadline>> GetHeadlinesAsync(int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NewsHeadline>>(new[]
            {
                new NewsHeadline("news-1", "Headline", "Reuters", Now, null),
            });
    }

    private sealed class StubCalendarFeed : ICalendarFeed
    {
        public Task<IReadOnlyList<EconomicCalendarEvent>> GetUpcomingAsync(
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<EconomicCalendarEvent>>(new[]
            {
                new EconomicCalendarEvent("econ-1", "USD", "CPI", "0.3%", Now.AddHours(1)),
            });
    }

    private sealed class RecordingFeedProvider : IFeedProvider
    {
        public int LastPage { get; private set; }
        public int LastPageSize { get; private set; }

        public Task<FeedPage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
        {
            LastPage = page;
            LastPageSize = pageSize;
            return Task.FromResult(new FeedPage(Array.Empty<FeedItem>(), page, pageSize, 0));
        }
    }

    private sealed class RecordingEventsProvider : IUpcomingEventsProvider
    {
        public int LastTake { get; private set; }

        public Task<IReadOnlyList<UpcomingEvent>> GetUpcomingAsync(int take, CancellationToken cancellationToken)
        {
            LastTake = take;
            return Task.FromResult<IReadOnlyList<UpcomingEvent>>(Array.Empty<UpcomingEvent>());
        }
    }
}
