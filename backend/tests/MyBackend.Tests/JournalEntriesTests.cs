using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalEntriesTests
{
    [Fact]
    public async Task CreateGetUpdateDelete_TradeEntry_HappyPath()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var userId = "user-a";

        var createRes = await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest(" TRADE ", "  Breakout setup  ", null, null, null, 4, "  Clean entry  "),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, createRes.Status);
        var created = createRes.Value!;
        Assert.Equal("trade", created.EntryKind);
        Assert.Equal("Breakout setup", created.Title);
        Assert.Null(created.ReviewPeriod);
        Assert.Null(created.PeriodStartUtc);
        Assert.Null(created.PeriodEndUtc);
        Assert.Equal((short)4, created.Rating);
        Assert.Equal("Clean entry", created.Summary);

        var fetched = await service.GetEntryAsync(userId, created.Id, CancellationToken.None);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);

        var list = await service.ListEntriesAsync(userId, "trade", 50, 0, CancellationToken.None);
        Assert.Single(list);

        var updateRes = await service.UpdateEntryAsync(
            userId,
            created.Id,
            new UpsertJournalEntryRequest("trade", "Updated title", null, null, null, null, "   "),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, updateRes.Status);
        Assert.Equal("Updated title", updateRes.Value!.Title);
        Assert.Null(updateRes.Value.Rating);
        Assert.Null(updateRes.Value.Summary);

        var deleteStatus = await service.DeleteEntryAsync(userId, created.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, deleteStatus);

        Assert.Null(await service.GetEntryAsync(userId, created.Id, CancellationToken.None));
        Assert.Empty(await service.ListEntriesAsync(userId, null, 50, 0, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAndUpdate_ReviewEntry_HappyPath()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var userId = "user-a";
        var start = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddDays(7);

        var createRes = await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("review", "Weekly review", " WEEKLY ", start, end, 5, "Good discipline"),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, createRes.Status);
        var created = createRes.Value!;
        Assert.Equal("review", created.EntryKind);
        Assert.Equal("weekly", created.ReviewPeriod);
        Assert.Equal(start, created.PeriodStartUtc);
        Assert.Equal(end, created.PeriodEndUtc);
        Assert.Equal((short)5, created.Rating);

        var updateRes = await service.UpdateEntryAsync(
            userId,
            created.Id,
            new UpsertJournalEntryRequest("review", "Monthly review", "monthly", start, start.AddDays(30), 3, null),
            CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, updateRes.Status);
        Assert.Equal("monthly", updateRes.Value!.ReviewPeriod);
        Assert.Equal((short)3, updateRes.Value.Rating);
    }

    [Fact]
    public async Task ListEntries_OrdersDescending_FiltersAndPaginates()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var baseTime = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

        db.Set<JournalEntryRecord>().AddRange(
            new JournalEntryRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EntryKind = "trade",
                Title = "First",
                CreatedAtUtc = baseTime,
                UpdatedAtUtc = baseTime
            },
            new JournalEntryRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EntryKind = "review",
                Title = "Second",
                ReviewPeriod = "daily",
                PeriodStartUtc = baseTime,
                PeriodEndUtc = baseTime.AddDays(1),
                CreatedAtUtc = baseTime.AddMinutes(1),
                UpdatedAtUtc = baseTime.AddMinutes(1)
            },
            new JournalEntryRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EntryKind = "trade",
                Title = "Third",
                CreatedAtUtc = baseTime.AddMinutes(2),
                UpdatedAtUtc = baseTime.AddMinutes(2)
            });
        await db.SaveChangesAsync();

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var page1 = await service.ListEntriesAsync(userId, null, 2, 0, CancellationToken.None);
        Assert.Equal(["Third", "Second"], page1.Select(e => e.Title).ToArray());

        var page2 = await service.ListEntriesAsync(userId, null, 2, 2, CancellationToken.None);
        Assert.Equal(["First"], page2.Select(e => e.Title).ToArray());

        var tradeOnly = await service.ListEntriesAsync(userId, "trade", 500, -10, CancellationToken.None);
        Assert.Equal(["Third", "First"], tradeOnly.Select(e => e.Title).ToArray());
    }

    [Fact]
    public async Task OwnershipIsolation_OtherUserReceivesNotFound()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var req = new UpsertJournalEntryRequest("trade", "Private entry", null, null, null, 4, null);
        var created = (await service.CreateEntryAsync("user-owner", req, CancellationToken.None)).Value!;

        Assert.Null(await service.GetEntryAsync("user-other", created.Id, CancellationToken.None));
        Assert.Empty(await service.ListEntriesAsync("user-other", null, 50, 0, CancellationToken.None));

        var upd = await service.UpdateEntryAsync("user-other", created.Id, req, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.NotFound, upd.Status);

        var del = await service.DeleteEntryAsync("user-other", created.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.NotFound, del);
    }

    [Fact]
    public async Task CreateEntry_RejectsInvalidInput()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var start = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);

        var badKind = await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("note", "  ", null, null, null, 6, null),
            CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badKind.Status);
        Assert.Contains("entryKind", badKind.Errors!.Keys);
        Assert.Contains("title", badKind.Errors.Keys);
        Assert.Contains("rating", badKind.Errors.Keys);

        var badReview = await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("review", new string('a', 201), "yearly", start, start, 0, null),
            CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badReview.Status);
        Assert.Contains("title", badReview.Errors!.Keys);
        Assert.Contains("reviewPeriod", badReview.Errors.Keys);
        Assert.Contains("periodEndUtc", badReview.Errors.Keys);
        Assert.Contains("rating", badReview.Errors.Keys);

        var tradeWithPeriod = await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("trade", "Bad trade", "daily", start, start.AddDays(1), null, null),
            CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, tradeWithPeriod.Status);
        Assert.Contains("reviewPeriod", tradeWithPeriod.Errors!.Keys);
        Assert.Contains("periodStartUtc", tradeWithPeriod.Errors.Keys);
        Assert.Contains("periodEndUtc", tradeWithPeriod.Errors.Keys);

        var controlCharTitle = await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("trade", "Bad\0Title", null, null, null, null, null),
            CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, controlCharTitle.Status);
        Assert.Contains("title", controlCharTitle.Errors!.Keys);
    }

    [Fact]
    public async Task DeleteEntry_LeavesLinkedTradeIntact()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

        var trade = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "manual",
            Source = "manual",
            Symbol = "XAUUSD",
            Direction = "buy",
            Volume = 1m,
            OpenedAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var entry = new JournalEntryRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryKind = "trade",
            Title = "Linked entry",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var link = new JournalEntryTradeRecord
        {
            JournalEntryId = entry.Id,
            TradeId = trade.Id,
            CreatedAtUtc = now
        };

        db.Set<TradeRecord>().Add(trade);
        db.Set<JournalEntryRecord>().Add(entry);
        db.Set<JournalEntryTradeRecord>().Add(link);
        await db.SaveChangesAsync();

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var deleteStatus = await service.DeleteEntryAsync(userId, entry.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, deleteStatus);

        Assert.Null(await db.Set<JournalEntryRecord>().SingleOrDefaultAsync(e => e.Id == entry.Id));
        Assert.NotNull(await db.Set<TradeRecord>().SingleOrDefaultAsync(t => t.Id == trade.Id));
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-entries-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
