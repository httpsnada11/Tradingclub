using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalManualTradesTests
{
    [Fact]
    public async Task CreateGetUpdateDelete_ManualTrade_HappyPath()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var userId = "user-a";
        var opened = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
        var closed = opened.AddHours(2);

        // Create
        var createRes = await service.CreateManualTradeAsync(
            userId,
            new UpsertManualTradeRequest(" xauusd ", "BUY", 1.5m, 2000m, 2010m, opened, closed, 1500m, -7.5m, -2.5m, "usd"),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, createRes.Status);
        var created = createRes.Value!;
        Assert.Equal("manual", created.Platform);
        Assert.Equal("manual", created.Source);
        Assert.Equal("XAUUSD", created.Symbol);
        Assert.Equal("buy", created.Direction);
        Assert.Equal("USD", created.Currency);
        Assert.Equal(1490m, created.NetPnl);

        // Get
        var fetched = await service.GetTradeAsync(userId, created.Id, CancellationToken.None);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);

        // List
        var list = await service.ListTradesAsync(userId, "xauusd", "buy", "manual", 50, 0, CancellationToken.None);
        Assert.Single(list);

        // Update
        var updateRes = await service.UpdateManualTradeAsync(
            userId,
            created.Id,
            new UpsertManualTradeRequest("EURUSD", "sell", 2m, 1.10m, 1.09m, opened, closed, 200m, -5m, 0m, "EUR"),
            CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, updateRes.Status);
        Assert.Equal("EURUSD", updateRes.Value!.Symbol);
        Assert.Equal("sell", updateRes.Value.Direction);
        Assert.Equal(195m, updateRes.Value.NetPnl);

        // Soft delete
        var deleteStatus = await service.DeleteManualTradeAsync(userId, created.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, deleteStatus);

        Assert.Null(await service.GetTradeAsync(userId, created.Id, CancellationToken.None));
        Assert.Empty(await service.ListTradesAsync(userId, null, null, null, 50, 0, CancellationToken.None));

        var raw = await db.Set<TradeRecord>().SingleAsync(t => t.Id == created.Id);
        Assert.NotNull(raw.DeletedAtUtc);
    }

    [Fact]
    public async Task CreateManualTrade_RejectsInvalidInput()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var opened = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

        var res = await service.CreateManualTradeAsync(
            "user-a",
            new UpsertManualTradeRequest("  ", "long", 0m, -1m, -2m, opened, opened.AddMinutes(-5), null, null, null, "TOOLONGCURRENCY"),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.ValidationFailed, res.Status);
        Assert.NotNull(res.Errors);
        Assert.Contains("symbol", res.Errors!.Keys);
        Assert.Contains("direction", res.Errors.Keys);
        Assert.Contains("volume", res.Errors.Keys);
        Assert.Contains("openPrice", res.Errors.Keys);
        Assert.Contains("closePrice", res.Errors.Keys);
        Assert.Contains("closedAtUtc", res.Errors.Keys);
        Assert.Contains("currency", res.Errors.Keys);
    }

    [Fact]
    public async Task OwnershipIsolation_OtherUserReceivesNotFound()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var opened = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

        var req = new UpsertManualTradeRequest("GBPUSD", "buy", 1m, 1.25m, null, opened, null, null, null, null, "USD");
        var created = (await service.CreateManualTradeAsync("user-owner", req, CancellationToken.None)).Value!;

        Assert.Null(await service.GetTradeAsync("user-other", created.Id, CancellationToken.None));
        Assert.Empty(await service.ListTradesAsync("user-other", null, null, null, 50, 0, CancellationToken.None));

        var upd = await service.UpdateManualTradeAsync("user-other", created.Id, req, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.NotFound, upd.Status);

        var del = await service.DeleteManualTradeAsync("user-other", created.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.NotFound, del);
    }

    [Fact]
    public async Task UpdateAndDelete_NonManualTrade_ReturnsConflict()
    {
        await using var db = CreateDb();
        var now = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);
        var syncedTrade = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = "user-a",
            Platform = "mt5",
            Source = "bridge_sync",
            Symbol = "XAUUSD",
            Direction = "buy",
            Volume = 1m,
            OpenedAtUtc = now,
            SchemaVersion = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Set<TradeRecord>().Add(syncedTrade);
        await db.SaveChangesAsync();

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var req = new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD");

        var upd = await service.UpdateManualTradeAsync("user-a", syncedTrade.Id, req, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Conflict, upd.Status);

        var del = await service.DeleteManualTradeAsync("user-a", syncedTrade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Conflict, del);
    }

    [Fact]
    public async Task Validation_RejectsOverflowPrecisionControlCharsAndFutureTimes()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var future = DateTime.UtcNow.AddDays(1);

        var res = await service.CreateManualTradeAsync(
            "user-a",
            new UpsertManualTradeRequest(
                "XAU\0USD",
                "buy",
                1_000_000_000_000m,
                1.123456789m,
                2m,
                future,
                future.AddHours(1),
                null,
                null,
                null,
                "US\nD"),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.ValidationFailed, res.Status);
        Assert.Contains("symbol", res.Errors!.Keys);
        Assert.Contains("currency", res.Errors.Keys);
        Assert.Contains("volume", res.Errors.Keys);
        Assert.Contains("openPrice", res.Errors.Keys);
        Assert.Contains("openedAtUtc", res.Errors.Keys);
        Assert.Contains("closedAtUtc", res.Errors.Keys);
    }

    [Fact]
    public async Task NetPnl_TreatsNullValuesAsZero()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var opened = DateTime.UtcNow.AddHours(-1);

        var res = await service.CreateManualTradeAsync(
            "user-a",
            new UpsertManualTradeRequest("EURUSD", "buy", 1m, 1.1m, null, opened, null, null, null, null, null),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, res.Status);
        Assert.Equal(0m, res.Value!.NetPnl);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-manual-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
