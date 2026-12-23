using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;
using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Shared.Events;
using Xunit;

namespace MyBackend.Tests;

public sealed class CalendarIngestTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dbName = Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Ingest_is_idempotent_and_publishes_only_real_revisions()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var bus = new InProcessEventBus();
        var revisions = new List<CalendarEventUpdated>();
        using var subscription = bus.Subscribe<CalendarEventUpdated>((updated, _) =>
        {
            revisions.Add(updated);
            return ValueTask.CompletedTask;
        });
        var service = NewService(store, bus);

        var first = await service.IngestAsync([Input()], 10, null, CancellationToken.None);
        var duplicate = await service.IngestAsync([Input()], 10, null, CancellationToken.None);
        Assert.Equal(1, first.Inserted);
        Assert.Equal(1, duplicate.Unchanged);
        Assert.Empty(revisions);

        var revised = await service.IngestAsync([Input() with { Actual = 2.7m, LastChangeId = 11 }], 11, null, CancellationToken.None);

        Assert.Equal(1, revised.Updated);

        var published = Assert.Single(revisions);
        Assert.Equal("2001", published.Id);

        var state = await store.GetStateAsync(CancellationToken.None);
        Assert.Equal(Now, state.LastReceivedUtc);
        Assert.Equal(11, state.LastChangeId);
    }

    [Fact]
    public async Task Invalid_items_are_rejected_without_persisting()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = NewService(store, new InProcessEventBus());

        var result = await service.IngestAsync([Input() with { StartsAtUtc = new DateTimeOffset(1900, 1, 1, 0, 0, 0, TimeSpan.Zero), Currency = "US", TitleEn = null, Impact = "urgent" }], 1, null, CancellationToken.None);

        Assert.Equal(0, result.Inserted);
        Assert.Equal(1, result.Rejected);
        Assert.NotEmpty(result.Errors.Single().Messages);
        Assert.Empty(await store.GetAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Reingest_updates_outcome_when_only_actual_outcome_changed()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = NewService(store, new InProcessEventBus());

        var first = await service.IngestAsync([Input() with { Actual = 2.7m, ActualOutcome = "none" }], 10, null, CancellationToken.None);
        Assert.Equal(1, first.Inserted);
        Assert.Equal(CalendarActualOutcome.None, Assert.Single(await store.GetAllAsync(CancellationToken.None)).ActualOutcome);

        var second = await service.IngestAsync([Input() with { Actual = 2.7m, ActualOutcome = "positive" }], 10, null, CancellationToken.None);

        Assert.Equal(1, second.Updated);
        var stored = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Equal(CalendarActualOutcome.Positive, stored.ActualOutcome);
    }
    [Fact]
    public async Task None_impact_maps_to_low_and_missing_spanish_title_is_translated()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = NewService(store, new InProcessEventBus());

        await service.IngestAsync([Input() with { Impact = "none", TitleEn = "Nonfarm Payrolls", TitleEs = null }], 1, null, CancellationToken.None);

        var stored = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Equal(EconomicImpact.Low, stored.Impact);
        Assert.Equal(CalendarTitleTranslations.Translate("Nonfarm Payrolls"), stored.TitleEs);
    }

    [Fact]
    public void Values_are_formatted_with_digits_multiplier_and_unit()
    {
        Assert.Equal("221K", CalendarValueFormatter.Format(221m, 0, 1_000, null));
        Assert.Equal("0.2%", CalendarValueFormatter.Format(0.2m, 1, 1, "percent"));
        Assert.Equal("225.60K", CalendarValueFormatter.Format(225.6m, 2, 1_000, null));
        Assert.Null(CalendarValueFormatter.Format(null, 2, 1, "%"));
        Assert.Equal("K", CalendarValueFormatter.DisplayUnit(1_000, null));
    }

    [Fact]
    public async Task Provider_maps_stored_rows_to_display_events()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        await store.UpsertAsync(
            new CalendarStoredEvent(
                1001,
                2001,
                Now,
                "United States",
                "USD",
                "CPI m/m",
                null,
                EconomicImpact.High,
                null,
                1_000,
                1,
                225.6m,
                210.2m,
                230.4m,
                211.1m,
                10,
                Now),
            CancellationToken.None);
        await store.SaveChangesAsync(CancellationToken.None);

        var provider = new MetaQuotesDbEventProvider(store);
        var item = Assert.Single(await provider.GetEventsAsync(CancellationToken.None));

        Assert.Equal("1001:2001", item.Id);
        Assert.Equal("225.6K", item.Forecast);
        Assert.Equal("211.1K", item.Previous);
        Assert.Equal("230.4K", item.Actual);
        Assert.Equal("K", item.Unit);
        Assert.Equal("CPI m/m", item.Title.Es);
    }

    [Fact]
    public async Task Ingest_normalizes_differing_utc_offsets_across_dst()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = NewService(store, new InProcessEventBus());

        await service.IngestAsync([Input() with { SourceValueId = 1, StartsAtUtc = new DateTimeOffset(2026, 3, 8, 1, 30, 0, TimeSpan.FromHours(-5)) }, Input() with { SourceValueId = 2, StartsAtUtc = new DateTimeOffset(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-4)) }], 1, null, CancellationToken.None);

        var stored = await store.GetAllAsync(CancellationToken.None);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 30, 0, TimeSpan.Zero), stored[0].StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 7, 30, 0, TimeSpan.Zero), stored[1].StartsAtUtc);
    }

    [Fact]
    public async Task Status_is_stale_without_a_receipt_or_past_the_threshold()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var options = Options.Create(new CalendarOptions
        {
            Provider = CalendarOptions.MetaQuotesProvider,
            StaleAfterMinutes = 15,
        });

        var empty = await new CalendarStatusService(store, new FixedTimeProvider(Now), options)
            .GetStatusAsync(CancellationToken.None);
        Assert.Null(empty.LastReceivedUtc);
        Assert.True(empty.Stale);

        await store.RecordReceiptAsync(Now, 5, null, CancellationToken.None);
        await store.SaveChangesAsync(CancellationToken.None);

        var fresh = await new CalendarStatusService(
                store,
                new FixedTimeProvider(Now.AddMinutes(10)),
                options)
            .GetStatusAsync(CancellationToken.None);
        Assert.False(fresh.Stale);

        var stale = await new CalendarStatusService(
                store,
                new FixedTimeProvider(Now.AddMinutes(20)),
                options)
            .GetStatusAsync(CancellationToken.None);
        Assert.True(stale.Stale);
    }

    [Fact]
    public async Task Mock_provider_status_is_never_stale()
    {
        using var db = NewDbContext();
        var options = Options.Create(new CalendarOptions { Provider = CalendarOptions.MockProvider });
        var status = await new CalendarStatusService(
                new EfCalendarEventStore(new TestDbContextFactory(_dbName)),
                new FixedTimeProvider(Now.AddDays(10)),
                options)
            .GetStatusAsync(CancellationToken.None);

        Assert.Null(status.LastReceivedUtc);
        Assert.False(status.Stale);
    }

    [Fact]
    public async Task Empty_heartbeat_updates_last_received_and_persists_across_restart()
    {
        var factory = new TestDbContextFactory(_dbName);
        using (var db = NewDbContext()) { await db.Database.EnsureCreatedAsync(); }
        var store = new EfCalendarEventStore(factory);
        var service = NewService(store, new InProcessEventBus());

        var result = await service.IngestAsync([], 77, true, CancellationToken.None);

        Assert.Equal(0, result.Inserted);
        Assert.Equal(0, result.Rejected);
        var state = await store.GetStateAsync(CancellationToken.None);
        Assert.Equal(Now, state.LastReceivedUtc);
        Assert.Equal(77, state.LastChangeId);
        Assert.True(state.TerminalConnected);

        // Restart simulation: new store/context instances, same DB.
        var restartedStore = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var restartedState = await restartedStore.GetStateAsync(CancellationToken.None);
        Assert.Equal(Now, restartedState.LastReceivedUtc);
        Assert.Equal(77, restartedState.LastChangeId);
        Assert.True(restartedState.TerminalConnected);
    }

    [Fact]
    public async Task Terminal_connected_flag_controls_staleness()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var options = Options.Create(new CalendarOptions { Provider = CalendarOptions.MetaQuotesProvider, StaleAfterMinutes = 15 });
        var statusService = new CalendarStatusService(store, new FixedTimeProvider(Now.AddMinutes(1)), options);

        await store.RecordReceiptAsync(Now, 1, true, CancellationToken.None);
        await store.SaveChangesAsync(CancellationToken.None);
        var connected = await statusService.GetStatusAsync(CancellationToken.None);
        Assert.False(connected.Stale);

        await store.RecordReceiptAsync(Now, 2, false, CancellationToken.None);
        await store.SaveChangesAsync(CancellationToken.None);
        var disconnected = await statusService.GetStatusAsync(CancellationToken.None);
        Assert.True(disconnected.Stale);

        // Missing field (older bridge) should not overwrite last known value.
        await store.RecordReceiptAsync(Now, 3, null, CancellationToken.None);
        await store.SaveChangesAsync(CancellationToken.None);
        var missing = await statusService.GetStatusAsync(CancellationToken.None);
        Assert.True(missing.Stale);
        var state = await store.GetStateAsync(CancellationToken.None);
        Assert.False(state.TerminalConnected);
    }

    [Fact]
    public async Task StartsAtServer_uses_configured_timezone_rule_test_rule_only()
    {
        // TEST RULE ONLY (not a broker rule): Windows "Eastern Standard Time" observes US DST.
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = new CalendarIngestService(store, new InProcessEventBus(), new FixedTimeProvider(Now),
            Options.Create(new CalendarOptions
            {
                ServerTimeZone = "Eastern Standard Time",
                ServerTimeZoneShiftHours = 0,
                Ingest = new CalendarIngestOptions { PastWindowDays = 4000, FutureWindowDays = 4000 }
            }));

        var winter = await service.IngestAsync([Input() with { SourceValueId = 10, StartsAtUtc = default, StartsAtServer = "2026-03-08T01:30:00", ServerGmtOffsetSecondsAtSend = -5 * 3600 }], 1, true, CancellationToken.None);
        var summer = await service.IngestAsync([Input() with { SourceValueId = 11, StartsAtUtc = default, StartsAtServer = "2026-03-08T03:30:00", ServerGmtOffsetSecondsAtSend = -4 * 3600 }], 2, true, CancellationToken.None);

        Assert.Equal(1, winter.Inserted);
        Assert.Equal(1, summer.Inserted);
        var rows = (await store.GetAllAsync(CancellationToken.None)).OrderBy(x => x.SourceValueId).ToList();
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 30, 0, TimeSpan.Zero), rows[0].StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 7, 30, 0, TimeSpan.Zero), rows[1].StartsAtUtc);

        var ambiguous = await service.IngestAsync([Input() with { SourceValueId = 12, StartsAtUtc = default, StartsAtServer = "2026-11-01T01:30:00", ServerGmtOffsetSecondsAtSend = -4 * 3600 }], 3, true, CancellationToken.None);
        Assert.Equal(1, ambiguous.Rejected);
    }

    [Fact]
    public async Task Broker_server_model_us_dst_plus_7_hours_handles_real_transitions()
    {
        // Broker model (user-provided): server clock = America/New_York local + fixed 7h.
        // Winter UTC+2, summer UTC+3, switches when US does (observed change UTC+3->UTC+2 on 2026-11-01).
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = new CalendarIngestService(store, new InProcessEventBus(), new FixedTimeProvider(Now),
            Options.Create(new CalendarOptions
            {
                ServerTimeZone = "America/New_York",
                ServerTimeZoneShiftHours = 7,
                Ingest = new CalendarIngestOptions { PastWindowDays = 4000, FutureWindowDays = 4000 }
            }));

        // 2026-03-08 US spring forward: NY 01:30 EST (UTC-5) valid => server 08:30 UTC+2 => 06:30Z.
        var beforeSpring = await service.IngestAsync([Input() with { SourceValueId = 100, StartsAtUtc = default, StartsAtServer = "2026-03-08T08:30:00", ServerGmtOffsetSecondsAtSend = 2 * 3600 }], 1, true, CancellationToken.None);
        // NY 02:30 nonexistent => server 09:30 invalid.
        var springNonexistent = await service.IngestAsync([Input() with { SourceValueId = 101, StartsAtUtc = default, StartsAtServer = "2026-03-08T09:30:00", ServerGmtOffsetSecondsAtSend = 2 * 3600 }], 2, true, CancellationToken.None);
        // NY 03:30 EDT (UTC-4) valid => server 10:30 UTC+3 => 07:30Z.
        var afterSpring = await service.IngestAsync([Input() with { SourceValueId = 102, StartsAtUtc = default, StartsAtServer = "2026-03-08T10:30:00", ServerGmtOffsetSecondsAtSend = 3 * 3600 }], 3, true, CancellationToken.None);

        // 2026-03-15 is between US and EU DST dates => must still be summer offset UTC+3.
        var betweenUsAndEu = await service.IngestAsync([Input() with { SourceValueId = 103, StartsAtUtc = default, StartsAtServer = "2026-03-15T15:00:00", ServerGmtOffsetSecondsAtSend = 3 * 3600 }], 4, true, CancellationToken.None);
        // 2026-10-28 (before US fallback, after EU fallback) => must still be UTC+3 by US rule.
        var beforeUsFallback = await service.IngestAsync([Input() with { SourceValueId = 104, StartsAtUtc = default, StartsAtServer = "2026-10-28T15:00:00", ServerGmtOffsetSecondsAtSend = 3 * 3600 }], 5, true, CancellationToken.None);

        // 2026-11-01 US fall back: NY 01:30 ambiguous => server 08:30 ambiguous.
        var fallAmbiguous = await service.IngestAsync([Input() with { SourceValueId = 105, StartsAtUtc = default, StartsAtServer = "2026-11-01T08:30:00", ServerGmtOffsetSecondsAtSend = 3 * 3600 }], 6, true, CancellationToken.None);
        // NY 02:30 EST valid => server 09:30 UTC+2 => 07:30Z.
        var afterFall = await service.IngestAsync([Input() with { SourceValueId = 106, StartsAtUtc = default, StartsAtServer = "2026-11-01T09:30:00", ServerGmtOffsetSecondsAtSend = 2 * 3600 }], 7, true, CancellationToken.None);

        Assert.Equal(1, beforeSpring.Inserted);
        Assert.Equal(1, springNonexistent.Rejected);
        Assert.Equal(1, afterSpring.Inserted);
        Assert.Equal(1, betweenUsAndEu.Inserted);
        Assert.Equal(1, beforeUsFallback.Inserted);
        Assert.Equal(1, fallAmbiguous.Rejected);
        Assert.Equal(1, afterFall.Inserted);

        var rows = (await store.GetAllAsync(CancellationToken.None)).OrderBy(x => x.SourceValueId).ToList();
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 6, 30, 0, TimeSpan.Zero), rows.Single(x => x.SourceValueId == 100).StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 7, 30, 0, TimeSpan.Zero), rows.Single(x => x.SourceValueId == 102).StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero), rows.Single(x => x.SourceValueId == 103).StartsAtUtc); // 15:00 server UTC+3
        Assert.Equal(new DateTimeOffset(2026, 10, 28, 12, 0, 0, TimeSpan.Zero), rows.Single(x => x.SourceValueId == 104).StartsAtUtc); // 15:00 server UTC+3
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 7, 30, 0, TimeSpan.Zero), rows.Single(x => x.SourceValueId == 106).StartsAtUtc);
    }

    [Fact]
    public async Task StartsAtServer_requires_configured_timezone_rule()
    {
        using var db = NewDbContext();
        var store = new EfCalendarEventStore(new TestDbContextFactory(_dbName));
        var service = new CalendarIngestService(store, new InProcessEventBus(), new FixedTimeProvider(Now),
            Options.Create(new CalendarOptions
            {
                ServerTimeZone = "",
                Ingest = new CalendarIngestOptions { PastWindowDays = 4000, FutureWindowDays = 4000 }
            }));

        var result = await service.IngestAsync([Input() with
        {
            SourceValueId = 20,
            StartsAtUtc = default,
            StartsAtServer = "2026-03-08T01:30:00",
            ServerGmtOffsetSecondsAtSend = -5 * 3600
        }], 1, true, CancellationToken.None);

        Assert.Equal(1, result.Rejected);
        Assert.Contains(result.Errors.Single().Messages, m => m.Contains("ServerTimeZone", StringComparison.Ordinal));
    }
    [Fact]
    public void Provider_selection_uses_configuration()
    {
        using var metaServices = BuildServices(CalendarOptions.MetaQuotesProvider);
        using (var scope = metaServices.CreateScope())
        {
            Assert.IsType<MetaQuotesDbEventProvider>(
                scope.ServiceProvider.GetRequiredService<IEconomicEventProvider>());
        }

        using var mockServices = BuildServices(CalendarOptions.MockProvider);
        var mock = mockServices.GetRequiredService<IEconomicEventProvider>();
        Assert.Equal("CachingEconomicEventProvider", mock.GetType().Name);
    }

    private static CalendarEventInput Input() => new(
        1001,
        2001,
        Now.AddDays(1),
        "United States",
        "USD",
        "CPI m/m",
        null,
        "high",
        "percent",
        1,
        2,
        2.5m,
        2.4m,
        null,
        null,
        10);

    private static CalendarIngestService NewService(ICalendarEventStore store, IEventBus bus)
        => new(
            store,
            bus,
            new FixedTimeProvider(Now),
            Options.Create(new CalendarOptions
            {
                Ingest = new CalendarIngestOptions
                {
                    PastWindowDays = 730,
                    FutureWindowDays = 730,
                },
            }));

    private AppDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;
        return new AppDbContext(options);
    }

    private static ServiceProvider BuildServices(string provider)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Calendar:Provider"] = provider,
            })
            .Build();

        var dbName = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddSingleton(TimeProvider.System);
        services.AddCalendarModule(configuration);
        return services.BuildServiceProvider();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}





