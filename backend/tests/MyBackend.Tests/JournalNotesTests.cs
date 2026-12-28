using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalNotesTests
{
    [Fact]
    public async Task CreateGetListUpdateDelete_HappyPath_AndKeepsEntryAndTradeOnDelete()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 11, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entry = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("trade", "Note entry", null, null, null, 4, null),
            CancellationToken.None)).Value!;

        var trade = (await service.CreateManualTradeAsync(
            userId,
            new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"),
            CancellationToken.None)).Value!;
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None)).Status);

        // Create two notes
        var n1Res = await service.CreateNoteAsync(userId, entry.Id, new UpsertJournalNoteRequest("  First note  "), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, n1Res.Status);
        Assert.Equal("First note", n1Res.Value!.Body);
        Assert.Equal(entry.Id, n1Res.Value.JournalEntryId);

        var n2Res = await service.CreateNoteAsync(userId, entry.Id, new UpsertJournalNoteRequest("Second note"), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, n2Res.Status);

        // Get
        var fetched = await service.GetNoteAsync(userId, entry.Id, n1Res.Value.Id, CancellationToken.None);
        Assert.NotNull(fetched);
        Assert.Equal("First note", fetched!.Body);

        // List (ordered by CreatedAtUtc ASC)
        var list = await service.ListNotesAsync(userId, entry.Id, 50, 0, CancellationToken.None);
        Assert.NotNull(list);
        Assert.Equal(2, list!.Count);
        Assert.Equal([n1Res.Value.Id, n2Res.Value!.Id], list.Select(n => n.Id).ToArray());

        // Update
        var upd = await service.UpdateNoteAsync(userId, entry.Id, n1Res.Value.Id, new UpsertJournalNoteRequest("  Updated note  "), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, upd.Status);
        Assert.Equal("Updated note", upd.Value!.Body);

        // Delete -> entry and trade remain intact
        var del = await service.DeleteNoteAsync(userId, entry.Id, n1Res.Value.Id, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, del);

        Assert.Null(await service.GetNoteAsync(userId, entry.Id, n1Res.Value.Id, CancellationToken.None));
        Assert.NotNull(await db.Set<JournalEntryRecord>().SingleOrDefaultAsync(e => e.Id == entry.Id));
        Assert.NotNull(await db.Set<TradeRecord>().SingleOrDefaultAsync(t => t.Id == trade.Id));
    }

    [Fact]
    public async Task CreateAndUpdateNote_RejectsInvalidBody()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var entry = (await service.CreateEntryAsync(
            userId,
            new UpsertJournalEntryRequest("trade", "Validation entry", null, null, null, null, null),
            CancellationToken.None)).Value!;

        var empty = await service.CreateNoteAsync(userId, entry.Id, new UpsertJournalNoteRequest("   "), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, empty.Status);
        Assert.Contains("body", empty.Errors!.Keys);

        var nullByte = await service.CreateNoteAsync(userId, entry.Id, new UpsertJournalNoteRequest("Bad\0Body"), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, nullByte.Status);
        Assert.Contains("body", nullByte.Errors!.Keys);

        var note = (await service.CreateNoteAsync(userId, entry.Id, new UpsertJournalNoteRequest("Valid"), CancellationToken.None)).Value!;
        var badUpdate = await service.UpdateNoteAsync(userId, entry.Id, note.Id, new UpsertJournalNoteRequest(""), CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badUpdate.Status);
        Assert.Contains("body", badUpdate.Errors!.Keys);
    }

    [Fact]
    public async Task OwnershipIsolation_AndMissingResources_ReturnNotFound()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entryA = (await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("trade", "Entry A", null, null, null, null, null),
            CancellationToken.None)).Value!;
        var entryA2 = (await service.CreateEntryAsync(
            "user-a",
            new UpsertJournalEntryRequest("trade", "Entry A2", null, null, null, null, null),
            CancellationToken.None)).Value!;
        var noteA = (await service.CreateNoteAsync(
            "user-a",
            entryA.Id,
            new UpsertJournalNoteRequest("Private note"),
            CancellationToken.None)).Value!;

        // Other user cannot list, get, create, update, or delete on user-a's entry/note
        Assert.Null(await service.ListNotesAsync("user-b", entryA.Id, 50, 0, CancellationToken.None));
        Assert.Null(await service.GetNoteAsync("user-b", entryA.Id, noteA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.CreateNoteAsync("user-b", entryA.Id, new UpsertJournalNoteRequest("Hack"), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, (await service.UpdateNoteAsync("user-b", entryA.Id, noteA.Id, new UpsertJournalNoteRequest("Hack"), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.DeleteNoteAsync("user-b", entryA.Id, noteA.Id, CancellationToken.None));

        // Wrong entryId returns NotFound / null
        Assert.Null(await service.GetNoteAsync("user-a", entryA2.Id, noteA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.UpdateNoteAsync("user-a", entryA2.Id, noteA.Id, new UpsertJournalNoteRequest("Wrong"), CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.DeleteNoteAsync("user-a", entryA2.Id, noteA.Id, CancellationToken.None));

        // Missing entryId / noteId
        Assert.Null(await service.ListNotesAsync("user-a", Guid.NewGuid(), 50, 0, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.CreateNoteAsync("user-a", Guid.NewGuid(), new UpsertJournalNoteRequest("Orphan"), CancellationToken.None)).Status);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-notes-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
