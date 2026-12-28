using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalEntryTradesTests
{
    [Fact]
    public async Task LinkListUnlink_HappyPath_SupportsManualAndSyncedTrades_AndKeepsTradeOnUnlink()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entry = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("review", "Session entry", "daily", now.AddDays(-1), now, 4, null),
            CancellationToken.None)).Value!;

        var manualTrade = (await service.CreateManualTradeAsync(
            userId,
            new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, 2010m, now.AddHours(-2), now.AddHours(-1), 100m, 0m, 0m, "USD"),
            CancellationToken.None)).Value!;

        var syncedTrade = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "mt5",
            Source = "bridge_sync",
            Symbol = "EURUSD",
            Direction = "sell",
            Volume = 2m,
            OpenedAtUtc = now.AddHours(-1),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Set<TradeRecord>().Add(syncedTrade);
        await db.SaveChangesAsync();

        // Link both
        var linkManual = await service.LinkTradeAsync(userId, entry.Id, manualTrade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, linkManual.Status);
        Assert.Equal(manualTrade.Id, linkManual.Value!.Id);

        var linkSynced = await service.LinkTradeAsync(userId, entry.Id, syncedTrade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, linkSynced.Status);
        Assert.Equal(syncedTrade.Id, linkSynced.Value!.Id);

        // List ordered by OpenedAtUtc DESC
        var linked = await service.ListLinkedTradesAsync(userId, entry.Id, CancellationToken.None);
        Assert.NotNull(linked);
        Assert.Equal([syncedTrade.Id, manualTrade.Id], linked!.Select(t => t.Id).ToArray());

        // Unlink manual trade -> actual trade remains
        var unlinkStatus = await service.UnlinkTradeAsync(userId, entry.Id, manualTrade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, unlinkStatus);

        Assert.NotNull(await db.Set<TradeRecord>().SingleOrDefaultAsync(t => t.Id == manualTrade.Id));
        var remaining = await service.ListLinkedTradesAsync(userId, entry.Id, CancellationToken.None);
        Assert.Single(remaining!);
        Assert.Equal(syncedTrade.Id, remaining![0].Id);
    }

    [Fact]
    public async Task LinkTrade_Duplicate_ReturnsConflict()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entry = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("trade", "Dup test", null, null, null, null, null),
            CancellationToken.None)).Value!;
        var trade = (await service.CreateManualTradeAsync(
            userId,
            new UpsertManualTradeRequest("GBPUSD", "buy", 1m, 1.25m, null, now, null, null, null, null, "USD"),
            CancellationToken.None)).Value!;

        var first = await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, first.Status);

        var second = await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Conflict, second.Status);
    }

    [Fact]
    public async Task OwnershipIsolation_AndMissingResources_ReturnNotFound()
    {
        await using var db = CreateDb();
        var now = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entryA = (await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("trade", "User A entry", null, null, null, null, null),
            CancellationToken.None)).Value!;
        var tradeA = (await service.CreateManualTradeAsync(
            "user-a",
            new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"),
            CancellationToken.None)).Value!;
        var tradeB = (await service.CreateManualTradeAsync(
            "user-b",
            new UpsertManualTradeRequest("EURUSD", "sell", 1m, 1.1m, null, now, null, null, null, null, "USD"),
            CancellationToken.None)).Value!;

        // Other user cannot list, link, or unlink entryA
        Assert.Null(await service.ListLinkedTradesAsync("user-b", entryA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.LinkTradeAsync("user-b", entryA.Id, tradeB.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.UnlinkTradeAsync("user-b", entryA.Id, tradeA.Id, CancellationToken.None));

        // User A cannot link User B's trade to User A's entry
        Assert.Equal(JournalServiceStatus.NotFound, (await service.LinkTradeAsync("user-a", entryA.Id, tradeB.Id, CancellationToken.None)).Status);

        // Missing resources
        Assert.Null(await service.ListLinkedTradesAsync("user-a", Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.LinkTradeAsync("user-a", Guid.NewGuid(), tradeA.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, (await service.LinkTradeAsync("user-a", entryA.Id, Guid.NewGuid(), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.UnlinkTradeAsync("user-a", entryA.Id, tradeA.Id, CancellationToken.None));
    }

    [Fact]
    public async Task SoftDeletedTrade_CannotBeLinked_AndExcludedFromList()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entry = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("trade", "Soft delete test", null, null, null, null, null),
            CancellationToken.None)).Value!;
        var trade = (await service.CreateManualTradeAsync(
            userId,
            new UpsertManualTradeRequest("USDJPY", "buy", 1m, 150m, null, now, null, null, null, null, "USD"),
            CancellationToken.None)).Value!;

        // Link, then soft-delete the trade -> excluded from linked list
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, await service.DeleteManualTradeAsync(userId, trade.Id, CancellationToken.None));
        Assert.Empty((await service.ListLinkedTradesAsync(userId, entry.Id, CancellationToken.None))!);

        // Soft-deleted trade cannot be linked to another entry
        var entry2 = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("trade", "Entry 2", null, null, null, null, null),
            CancellationToken.None)).Value!;
        Assert.Equal(JournalServiceStatus.NotFound, (await service.LinkTradeAsync(userId, entry2.Id, trade.Id, CancellationToken.None)).Status);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-entry-trades-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
