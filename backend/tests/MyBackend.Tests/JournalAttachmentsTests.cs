using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalAttachmentsTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] WebpBytes = [(byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x12, 0x00, 0x00, 0x00, (byte)'W', (byte)'E', (byte)'B', (byte)'P'];
    private static readonly byte[] PdfBytes = [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', (byte)'1', (byte)'.', (byte)'4'];

    [Fact]
    public async Task UploadListDownloadDelete_HappyPath_AndKeepsEntryAndTradeOnDelete()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 13, 0, 0, DateTimeKind.Utc);
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "Chart entry", null, null, null, 5, null), CancellationToken.None)).Value!;
        var trade = (await service.CreateManualTradeAsync(userId, new UpsertManualTradeRequest("XAUUSD", "buy", 1m, 2000m, null, now, null, null, null, null, "USD"), CancellationToken.None)).Value!;
        Assert.Equal(JournalServiceStatus.Ok, (await service.LinkTradeAsync(userId, entry.Id, trade.Id, CancellationToken.None)).Status);

        var png = await service.CreateAttachmentAsync(userId, entry.Id, "..\\folder/chart.png", "image/png", PngBytes, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, png.Status);
        Assert.Equal("chart.png", png.Value!.FileName);
        Assert.Equal("image/png", png.Value.ContentType);
        Assert.Equal(PngBytes.Length, png.Value.SizeBytes);

        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateAttachmentAsync(userId, entry.Id, "shot.jpg", "image/jpeg", JpegBytes, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateAttachmentAsync(userId, entry.Id, "shot.webp", "image/webp", WebpBytes, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, (await service.CreateAttachmentAsync(userId, entry.Id, "report.pdf", "application/pdf", PdfBytes, CancellationToken.None)).Status);

        var list = await service.ListAttachmentsAsync(userId, entry.Id, CancellationToken.None);
        Assert.NotNull(list);
        Assert.Equal(4, list!.Count);

        var downloaded = await service.GetAttachmentAsync(userId, entry.Id, png.Value.Id, CancellationToken.None);
        Assert.NotNull(downloaded);
        Assert.Equal(PngBytes, downloaded!.Content);

        // Delete attachment -> entry and trade remain intact
        Assert.Equal(JournalServiceStatus.Ok, await service.DeleteAttachmentAsync(userId, entry.Id, png.Value.Id, CancellationToken.None));
        Assert.Null(await service.GetAttachmentAsync(userId, entry.Id, png.Value.Id, CancellationToken.None));
        Assert.NotNull(await db.Set<JournalEntryRecord>().SingleOrDefaultAsync(e => e.Id == entry.Id));
        Assert.NotNull(await db.Set<TradeRecord>().SingleOrDefaultAsync(t => t.Id == trade.Id));
    }

    [Fact]
    public async Task UploadAttachment_RejectsInvalidTypeEmptyOversizeSpoofedAndControlChars()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var entry = (await service.CreateEntryAsync(userId, new UpsertJournalEntryRequest("trade", "Val entry", null, null, null, null, null), CancellationToken.None)).Value!;

        var badType = await service.CreateAttachmentAsync(userId, entry.Id, "script.js", "application/javascript", [1, 2, 3], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badType.Status);
        Assert.Contains("contentType", badType.Errors!.Keys);

        var empty = await service.CreateAttachmentAsync(userId, entry.Id, "empty.png", "image/png", [], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, empty.Status);
        Assert.Contains("file", empty.Errors!.Keys);

        var oversize = new byte[JournalService.MaxAttachmentSizeBytes + 1];
        PngBytes.CopyTo(oversize, 0);
        var tooBig = await service.CreateAttachmentAsync(userId, entry.Id, "big.png", "image/png", oversize, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, tooBig.Status);
        Assert.Contains("file", tooBig.Errors!.Keys);

        var spoofed = await service.CreateAttachmentAsync(userId, entry.Id, "fake.png", "image/png", PdfBytes, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, spoofed.Status);
        Assert.Contains("file", spoofed.Errors!.Keys);

        var badName = await service.CreateAttachmentAsync(userId, entry.Id, "bad\0name.png", "image/png", PngBytes, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badName.Status);
        Assert.Contains("fileName", badName.Errors!.Keys);
    }

    [Fact]
    public async Task OwnershipIsolation_AndMissingResources_ReturnNotFound()
    {
        await using var db = CreateDb();
        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);

        var entryA = (await service.CreateEntryAsync("user-a", new UpsertJournalEntryRequest("trade", "Entry A", null, null, null, null, null), CancellationToken.None)).Value!;
        var entryA2 = (await service.CreateEntryAsync("user-a", new UpsertJournalEntryRequest("trade", "Entry A2", null, null, null, null, null), CancellationToken.None)).Value!;
        var attA = (await service.CreateAttachmentAsync("user-a", entryA.Id, "chart.png", "image/png", PngBytes, CancellationToken.None)).Value!;

        Assert.Null(await service.ListAttachmentsAsync("user-b", entryA.Id, CancellationToken.None));
        Assert.Null(await service.GetAttachmentAsync("user-b", entryA.Id, attA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.CreateAttachmentAsync("user-b", entryA.Id, "x.png", "image/png", PngBytes, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.NotFound, await service.DeleteAttachmentAsync("user-b", entryA.Id, attA.Id, CancellationToken.None));

        // Mismatched entryId
        Assert.Null(await service.GetAttachmentAsync("user-a", entryA2.Id, attA.Id, CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, await service.DeleteAttachmentAsync("user-a", entryA2.Id, attA.Id, CancellationToken.None));

        // Missing entry
        Assert.Null(await service.ListAttachmentsAsync("user-a", Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(JournalServiceStatus.NotFound, (await service.CreateAttachmentAsync("user-a", Guid.NewGuid(), "x.png", "image/png", PngBytes, CancellationToken.None)).Status);
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-attachments-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
