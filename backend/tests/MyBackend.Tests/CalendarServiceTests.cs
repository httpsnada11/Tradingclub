using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;
using Xunit;

namespace MyBackend.Tests;

public class CalendarServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetEvents_filters_by_impact_and_currency()
    {
        var provider = new StubProvider(
            Event("e1", "USD", EconomicImpact.High, Now.AddHours(1)),
            Event("e2", "USD", EconomicImpact.Low, Now.AddHours(2)),
            Event("e3", "EUR", EconomicImpact.High, Now.AddHours(3)),
            Event("e4", "GLOBAL", EconomicImpact.High, Now.AddHours(4)));

        var service = new CalendarService(provider, new FixedTimeProvider(Now));

        var events = await service.GetEventsAsync(
            Now,
            Now.AddDays(1),
            EconomicImpact.High,
            "usd",
            CancellationToken.None);

        var single = Assert.Single(events);
        Assert.Equal("e1", single.Id);
    }

    [Fact]
    public async Task GetEvents_without_filters_returns_range_only_in_utc_order()
    {
        var provider = new StubProvider(
            Event("e2", "EUR", EconomicImpact.Low, Now.AddHours(5)),
            Event("e1", "USD", EconomicImpact.High, Now.AddHours(1)),
            Event("e3", "JPY", EconomicImpact.Medium, Now.AddDays(3)));

        var service = new CalendarService(provider, new FixedTimeProvider(Now));

        var events = await service.GetEventsAsync(
            Now,
            Now.AddDays(1),
            impact: null,
            currency: null,
            CancellationToken.None);

        Assert.Equal(new[] { "e1", "e2" }, events.Select(item => item.Id));
    }

    [Fact]
    public async Task GetDailyCounts_buckets_events_in_the_requested_time_zone()
    {
        // 23:30 UTC is still Jan 1 in UTC but already Jan 2 in UTC+9.
        var provider = new StubProvider(
            Event("e1", "JPY", EconomicImpact.High, new DateTimeOffset(2026, 1, 1, 23, 30, 0, TimeSpan.Zero)),
            Event("e2", "JPY", EconomicImpact.Medium, new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero)));

        var service = new CalendarService(provider, new FixedTimeProvider(Now));
        var utc = TimeZoneInfo.Utc;
        var plusNine = TimeZoneInfo.CreateCustomTimeZone("Test/PlusNine", TimeSpan.FromHours(9), "Plus 9", "Plus 9");

        var utcDays = await service.GetDailyCountsAsync(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 2),
            utc,
            CancellationToken.None);

        var tokyoDays = await service.GetDailyCountsAsync(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 2),
            plusNine,
            CancellationToken.None);

        var utcJan1 = Assert.Single(utcDays, day => day.Date == new DateOnly(2026, 1, 1));
        var tokyoJan2 = Assert.Single(tokyoDays, day => day.Date == new DateOnly(2026, 1, 2));

        Assert.Equal(1, utcJan1.High);
        Assert.Equal(1, utcJan1.Medium);
        Assert.Equal(1, tokyoJan2.High);
    }

    [Fact]
    public async Task GetNextHighImpact_skips_past_and_non_high_events()
    {
        var provider = new StubProvider(
            Event("past-high", "USD", EconomicImpact.High, Now.AddHours(-1)),
            Event("future-medium", "USD", EconomicImpact.Medium, Now.AddHours(1)),
            Event("future-high", "EUR", EconomicImpact.High, Now.AddHours(5)));

        var service = new CalendarService(provider, new FixedTimeProvider(Now));

        var next = await service.GetNextHighImpactAsync(CancellationToken.None);

        Assert.NotNull(next);
        Assert.Equal("future-high", next!.Id);
    }

    [Fact]
    public async Task GetNextHighImpact_returns_null_when_there_is_no_future_high_event()
    {
        var provider = new StubProvider(
            Event("past-high", "USD", EconomicImpact.High, Now.AddHours(-1)),
            Event("future-low", "USD", EconomicImpact.Low, Now.AddHours(1)));

        var service = new CalendarService(provider, new FixedTimeProvider(Now));

        var next = await service.GetNextHighImpactAsync(CancellationToken.None);

        Assert.Null(next);
    }

    private static EconomicEvent Event(string id, string currency, EconomicImpact impact, DateTimeOffset start) =>
        new(
            id,
            start,
            currency,
            "Test",
            new LocalizedText("Title", "Título"),
            impact,
            "1.0%",
            "0.9%",
            null,
            "%");

    private sealed class StubProvider : IEconomicEventProvider
    {
        private readonly IReadOnlyList<EconomicEvent> _events;

        public StubProvider(params EconomicEvent[] events)
        {
            _events = events;
        }

        public Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken) =>
            Task.FromResult(_events);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
