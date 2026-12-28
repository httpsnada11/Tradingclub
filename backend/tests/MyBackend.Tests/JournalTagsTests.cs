using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalTagsTests
{
    [Fact]
    public async Task TagCrud_AndAssignmentLifecycle_KeepsEntryAndTradeOnDelete()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var createTag = await service.CreateTagAsync(userId, new UpsertJournalTagRequest("  Breakout  ", " SETUP ", " #10B981 "), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, createTag.Status);
        var tag = createTag.Value!;
        Assert.Equal("Breakout", tag.Name);
        Assert.Equal("setup", tag.Kind);
        Assert.Equal("#10B981", tag.Color);

        var listAll = await service.ListTagsAsync(userId, null, 50, 0, CancellationToken.None);
        Assert.Single(listAll);
        var listKind = await service.ListTagsAsync(userId, "SETUP", 50, 0, CancellationToken.None);
        Assert.Single(listKind);
        Assert.Empty(await service.ListTagsAsync(userId, "tag", 50, 0, CancellationToken.None));

        var entry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "Tag entry", null, null, null, 4, null), CancellationToken.None)).Value!;
        var trade = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None)).Status);

        // Assign + duplicate prevention
        Assert.Equal(JournalServiceStatus.Ok, (await service.AssignTagAsync(userId, entry.Id, tag.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Conflict, (await service.AssignTagAsync(userId, entry.Id, tag.Id, CancellationToken.None)).Status);

        var entryTags = await service.ListEntryTagsAsync(userId, entry.Id, CancellationToken.None);
        Assert.Single(entryTags!);
        Assert.Equal(tag.Id, entryTags![0].Id);

        // Update tag
        var updated = await service.UpdateTagAsync(userId, tag.Id, new UpsertJournalTagRequest("Trend", "setup", "   "), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, updated.Status);
        Assert.Equal("Trend", updated.Value!.Name);
        Assert.Null(updated.Value.Color);

        // Delete tag -> entry and trade remain intact, entry tag list becomes empty
        Assert.Equal(JournalServiceStatus.Ok, await service.DeleteTagAsync(userId, tag.Id, CancellationToken.None));
        Assert.Empty((await service.ListEntryTagsAsync(userId, entry.Id, CancellationToken.None))!);
        Assert.NotNull(await db.Set<JournalEntryRecord>().SingleOrDefaultAsync(e => e.Id == entry.Id));
        Assert.NotNull(await db.Set<TradeRecord>().SingleOrDefaultAsync(t => t.Id == trade.Id));
    }

    [Fact]
    public async Task DuplicateTags_CaseInsensitivePerUserAndKind_ReturnsConflict()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync("user-a", new UpsertJournalTagRequest("FOMO", "tag", null), CancellationToken.None)).Status);
        // Same user, kind, normalized name
        Assert.Equal(JournalServiceStatus.Conflict, (await service.CreateTagAsync("user-a", new UpsertJournalTagRequest(" fomo ", "TAG", null), CancellationToken.None)).Status);
        // Different kind -> allowed
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync("user-a", new UpsertJournalTagRequest("fomo", "setup", null), CancellationToken.None)).Status);
        // Different user -> allowed
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateTagAsync("user-b", new UpsertJournalTagRequest("fomo", "tag", null), CancellationToken.None)).Status);
    }

    [Fact]
    public async Task CreateTag_RejectsInvalidInput()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var bad = await service.CreateTagAsync("user-a", new UpsertJournalTagRequest("  ", new string('k', 17), new string('c', 21)), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, bad.Status);
        Assert.Contains("name", bad.Errors!.Keys);
        Assert.Contains("kind", bad.Errors.Keys);
        Assert.Contains("color", bad.Errors.Keys);

        var controlChars = await service.CreateTagAsync("user-a", new UpsertJournalTagRequest("a\0b", "x\ny", "#fff\0"), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, controlChars.Status);
        Assert.Contains("name", controlChars.Errors!.Keys);
        Assert.Contains("kind", controlChars.Errors.Keys);
        Assert.Contains("color", controlChars.Errors.Keys);
    }

    [Fact]
    public async Task OwnershipIsolation_AndRemoveTag_WorkCorrectly()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entryA = (await service.CreateEntryAsync("user-a", new UpsertJournalEntryRequest("trade", "Entry A", null, null, null, null, null), CancellationToken.None)).Value!;
        var tagA = (await service.CreateTagAsync("user-a", new UpsertJournalTagRequest("A+", "setup", null), CancellationToken.None)).Value!;
        var tagB = (await service.CreateTagAsync("user-b", new UpsertJournalTagRequest("B+", "setup", null), CancellationToken.None)).Value!;

        Assert.Equal(JournalServiceStatus.NotFound, (await service.UpdateTagAsync("user-b", tagA.Id, new UpsertJournalTagRequest("X", "setup", null), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.DeleteTagAsync("user-b", tagA.Id, CancellationToken.None));
        Assert.Null(await service.ListEntryTagsAsync("user-b", entryA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.AssignTagAsync("user-a", entryA.Id, tagB.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, (await service.AssignTagAsync("user-b", entryA.Id, tagA.Id, CancellationToken.None)).Status);

        Assert.Equal(JournalServiceStatus.Ok, (await service.AssignTagAsync("user-a", entryA.Id, tagA.Id, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.RemoveTagAsync("user-b", entryA.Id, tagA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.Ok, await service.RemoveTagAsync("user-a", entryA.Id, tagA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, await service.RemoveTagAsync("user-a", entryA.Id, tagA.Id, CancellationToken.None));
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-tags-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
