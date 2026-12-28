using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Domain;
using MyBackend.Modules.Journal.Infrastructure;
using MyBackend.Shared.Events;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalReviewFixesTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01];

    [Fact]
    public async Task TradeLinks_EnforceCardinality_ReplaceAll_PreserveSoftDeletedLinks_AndRejectDowngrade()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        var bus = new InProcessEventBus();
        var updatedEvents = new List<JournalEntryUpdatedEvent>();
        using var sub = bus.Subscribe<JournalEntryUpdatedEvent>((e, _) =>
        {
            updatedEvents.Add(e);
            return ValueTask.CompletedTask;
        });

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System, bus);
        var tradeEntry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "T1", null, null, null, null, null), CancellationToken.None)).Value!;
        var reviewEntry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("review", "R1", "daily", now.AddDays(-1), now, null, null), CancellationToken.None)).Value!;
        var t1 = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;
        var t2 = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("EURUSD", "sell", 1m, 1.1m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;

        // Trade entry allows 0..1
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, tradeEntry.Id, t1.Id, CancellationToken.None)).Status);
        var overLimit = await service.LinkTradeAsync(userId, tradeEntry.Id, t2.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, overLimit.Status);
        Assert.Contains("tradeId", overLimit.Errors!.Keys);

        // Review entry allows 2 links; downgrade to trade must fail with 400 on entryKind
        Assert.Equal(JournalServiceStatus.Ok, (await service.ReplaceEntryTradesAsync(userId, reviewEntry.Id, [t1.Id, t2.Id], CancellationToken.None)).Status);
        var downgrade = await service.UpdateEntryAsync(userId, reviewEntry.Id, new UpsertJournalEntryRequest("trade", "R1", null, null, null, null, null), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, downgrade.Status);
        Assert.Contains("entryKind", downgrade.Errors!.Keys);

        // Soft-delete t1: keeping t1 in replace-all preserves existing link
        Assert.Equal(JournalServiceStatus.Ok, await service.DeleteManualTradeAsync(userId, t1.Id, CancellationToken.None));
        var preserveRes = await service.ReplaceEntryTradesAsync(userId, reviewEntry.Id, [t1.Id, t2.Id], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, preserveRes.Status);
        Assert.True(await db.Set<JournalEntryTradeRecord>().AnyAsync(l => l.JournalEntryId == reviewEntry.Id && l.TradeId == t1.Id));

        // Events published for LinkTrade and the changed ReplaceEntryTrades (not the unchanged preserve call)
        Assert.Equal(2, updatedEvents.Count);
    }

    [Fact]
    public async Task Tags_ValidateKindAndHexColor_AndPaginateAt100()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync(userId, new UpsertJournalTagRequest("T1", "tag", "#abc"), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync(userId, new UpsertJournalTagRequest("T2", "setup", "#12ABEF"), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync(userId, new UpsertJournalTagRequest("T3", "setup", null), CancellationToken.None)).Status);

        var badKind = await service.CreateTagAsync(userId, new UpsertJournalTagRequest("Bad", "emotion", null), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badKind.Status);
        Assert.Contains("kind", badKind.Errors!.Keys);

        var badColor = await service.CreateTagAsync(userId, new UpsertJournalTagRequest("Bad", "tag", "red"), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badColor.Status);
        Assert.Contains("color", badColor.Errors!.Keys);

        // Seed 105 tags -> ListTags caps at 100
        for (var i = 0; i < 105; i++)
        {
            db.Set<JournalTagRecord>().Add(new JournalTagRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = $"tag-{i:D3}",
                NormalizedName = $"tag-{i:D3}",
                Kind = "tag",
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync();

        var capped = await service.ListTagsAsync(userId, null, 500, 0, CancellationToken.None);
        Assert.Equal(100, capped.Count);
    }

    [Fact]
    public async Task TextLimits_SummaryAndNoteBody_Allow5000_Reject5001()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var okEntry = await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "T", null, null, null, null, new string('a', 5000)), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, okEntry.Status);

        var badEntry = await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "T", null, null, null, null, new string('a', 5001)), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badEntry.Status);
        Assert.Contains("summary", badEntry.Errors!.Keys);

        var okNote = await service.CreateNoteAsync(userId, okEntry.Value!.Id, new UpsertJournalNoteRequest(new string('b', 5000)), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, okNote.Status);

        var badNote = await service.CreateNoteAsync(userId, okEntry.Value.Id, new UpsertJournalNoteRequest(new string('b', 5001)), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badNote.Status);
        Assert.Contains("body", badNote.Errors!.Keys);
    }

    [Fact]
    public async Task Attachments_Enforce2MiB_AndMax10PerEntry()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var entry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "Att", null, null, null, null, null), CancellationToken.None)).Value!;

        Assert.Equal(2 * 1024 * 1024, JournalService.MaxAttachmentSizeBytes);

        var exactLimit = new byte[JournalService.MaxAttachmentSizeBytes];
        PngBytes.CopyTo(exactLimit, 0);
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateAttachmentAsync(userId, entry.Id, "ok.png", "image/png", exactLimit, CancellationToken.None)).Status);

        var overLimit = new byte[JournalService.MaxAttachmentSizeBytes + 1];
        PngBytes.CopyTo(overLimit, 0);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.CreateAttachmentAsync(userId, entry.Id, "big.png", "image/png", overLimit, CancellationToken.None)).Status);

        for (var i = 1; i < EfJournalStore.MaxAttachmentsPerEntry; i++)
        {
            Assert.Equal(JournalServiceStatus.Ok, (await service.CreateAttachmentAsync(userId, entry.Id, $"a{i}.png", "image/png", PngBytes, CancellationToken.None)).Status);
        }

        var eleventh = await service.CreateAttachmentAsync(userId, entry.Id, "a10.png", "image/png", PngBytes, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Conflict, eleventh.Status);
    }

    [Fact]
    public async Task PerformanceCustomRange_EnforcesRequiredBoundsPastAnd366DayMax()
    {
        await using var db = CreateDb();
        var now = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        var service = new JournalService(new EfJournalStore(db), new FixedTimeProvider(now));

        // Missing bounds
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.GetPerformanceSummaryAsync("u", "custom", null, now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.GetPerformanceSummaryAsync("u", "custom", now.UtcDateTime.AddDays(-5), null, null, null, null, CancellationToken.None)).Status);
        // Future toUtc
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.GetPerformanceSummaryAsync("u", "custom", now.UtcDateTime.AddDays(-5), now.UtcDateTime.AddDays(1), null, null, null, CancellationToken.None)).Status);
        // > 366 days
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.GetPerformanceSummaryAsync("u", "custom", now.UtcDateTime.AddDays(-367), now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
        // Exactly 366 days -> OK
        Assert.Equal(JournalServiceStatus.Ok, (await service.GetPerformanceSummaryAsync("u", "custom", now.UtcDateTime.AddDays(-366), now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task FailedEntryCreate_PublishesNoEvent()
    {
        await using var db = CreateDb();
        var bus = new InProcessEventBus();
        var count = 0;
        using var sub = bus.Subscribe<JournalEntryCreatedEvent>((_, _) =>
        {
            count++;
            return ValueTask.CompletedTask;
        });

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System, bus);
        var res = await service.CreateEntryAsync("u", new UpsertJournalEntryRequest("invalid", "", null, null, null, null, null), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, res.Status);
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task JournalEntryUpdated_PublishedForLinkUnlinkAndReplace_NotOnFailure()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        var bus = new InProcessEventBus();
        var events = new List<JournalEntryUpdatedEvent>();
        using var sub = bus.Subscribe<JournalEntryUpdatedEvent>((e, _) =>
        {
            events.Add(e);
            return ValueTask.CompletedTask;
        });

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System, bus);
        var entry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("review", "R", "daily", now.AddDays(-1), now, null, null), CancellationToken.None)).Value!;
        var t1 = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;
        var t2 = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("EURUSD", "sell", 1m, 1.1m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;

        // Link publishes
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, entry.Id, t1.Id, CancellationToken.None)).Status);
        Assert.Single(events);

        // Unlink publishes
        Assert.Equal(JournalServiceStatus.Ok, await service.UnlinkTradeAsync(userId, entry.Id, t1.Id, CancellationToken.None));
        Assert.Equal(2, events.Count);

        // Changed replace-all publishes
        Assert.Equal(JournalServiceStatus.Ok, (await service.ReplaceEntryTradesAsync(userId, entry.Id, [t1.Id, t2.Id], CancellationToken.None)).Status);
        Assert.Equal(3, events.Count);

        // Unchanged replace-all does NOT publish
        Assert.Equal(JournalServiceStatus.Ok, (await service.ReplaceEntryTradesAsync(userId, entry.Id, [t1.Id, t2.Id], CancellationToken.None)).Status);
        Assert.Equal(3, events.Count);

        // Failed replace-all (invalid trade ID) does NOT publish
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.ReplaceEntryTradesAsync(userId, entry.Id, [Guid.NewGuid()], CancellationToken.None)).Status);
        Assert.Equal(3, events.Count);

        // Plain field updates (title, summary) each publish exactly one event; failed update publishes none
        Assert.Equal(JournalServiceStatus.Ok, (await service.UpdateEntryAsync(userId, entry.Id, new UpsertJournalEntryRequest("review", "New title", "daily", now.AddDays(-1), now, null, null), CancellationToken.None)).Status);
        Assert.Equal(4, events.Count);
        Assert.Equal(JournalServiceStatus.Ok, (await service.UpdateEntryAsync(userId, entry.Id, new UpsertJournalEntryRequest("review", "New title", "daily", now.AddDays(-1), now, null, "New summary"), CancellationToken.None)).Status);
        Assert.Equal(5, events.Count);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await service.UpdateEntryAsync(userId, entry.Id, new UpsertJournalEntryRequest("review", "", "daily", now.AddDays(-1), now, null, null), CancellationToken.None)).Status);
        Assert.Equal(5, events.Count);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-fixes-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
