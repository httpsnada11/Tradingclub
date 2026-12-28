using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using MyBackend.Data;
using MyBackend.Modules.Journal.Infrastructure;
using MyBackend.Models;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalSchemaTests
{
    [Fact]
    public void ForeignKeys_HaveApprovedDeleteBehaviors()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        Assert.Equal(DeleteBehavior.Restrict, ForeignKeyTo(model, typeof(TradeRecord), typeof(ConnectedAccountRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.NoAction, ForeignKeyTo(model, typeof(JournalEntryTradeRecord), typeof(TradeRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(JournalEntryTradeRecord), typeof(JournalEntryRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(TradeRecord), typeof(User)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(ConnectedAccountRecord), typeof(User)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(JournalEntryRecord), typeof(User)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(TradeFillRecord), typeof(TradeRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(JournalNoteRecord), typeof(JournalEntryRecord)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Cascade, ForeignKeyTo(model, typeof(JournalAttachmentRecord), typeof(JournalEntryRecord)).DeleteBehavior);
    }

    [Fact]
    public void JournalEntries_HaveNoDirectTradeIdColumn_AndRequiredIndexesExist()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var entryType = model.FindEntityType(typeof(JournalEntryRecord))!;

        Assert.Null(entryType.FindProperty("TradeId"));
        Assert.DoesNotContain(entryType.GetProperties(), p => p.GetColumnName() == "trade_id");

        var entryIndex = Assert.Single(
            entryType.GetIndexes(),
            i => i.Properties.Count == 2
                && i.Properties[0].Name == nameof(JournalEntryRecord.UserId)
                && i.Properties[1].Name == nameof(JournalEntryRecord.CreatedAtUtc));
        Assert.Equal(new[] { false, true }, entryIndex.IsDescending);

        var tradesType = model.FindEntityType(typeof(TradeRecord))!;
        Assert.Contains(tradesType.GetIndexes(), i =>
            i.IsUnique
            && i.Properties.Count == 2
            && i.Properties[0].Name == nameof(TradeRecord.ConnectedAccountId)
            && i.Properties[1].Name == nameof(TradeRecord.ExternalTradeId));

        var accountType = model.FindEntityType(typeof(ConnectedAccountRecord))!;
        Assert.Contains(accountType.GetIndexes(), i =>
            i.IsUnique
            && i.Properties.Count == 3
            && i.Properties[0].Name == nameof(ConnectedAccountRecord.Platform)
            && i.Properties[1].Name == nameof(ConnectedAccountRecord.Server)
            && i.Properties[2].Name == nameof(ConnectedAccountRecord.ExternalAccountId));
    }

    [Fact]
    public void PlatformAndSource_HaveNoDbCheckConstraints()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var tradesType = model.FindEntityType(typeof(TradeRecord))!;

        Assert.DoesNotContain(
            tradesType.GetCheckConstraints(),
            c => c.Sql.Contains("source", StringComparison.OrdinalIgnoreCase)
                || c.Sql.Contains("platform", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("jsonb", tradesType.FindProperty(nameof(TradeRecord.RawPayload))!.FindAnnotation("Relational:ColumnType")?.Value);
    }

    [Fact]
    public async Task DeletingJournalEntry_DoesNotDeleteLinkedTradesOrFills()
    {
        await using var dbContext = CreateContext();
        var graph = await SeedGraphAsync(dbContext, Guid.NewGuid().ToString("N"));

        await dbContext.Entry(graph.Entry).Collection(e => e.TradeLinks).LoadAsync();
        await dbContext.Entry(graph.Entry).Collection(e => e.Notes).LoadAsync();
        await dbContext.Entry(graph.Entry).Collection(e => e.Attachments).LoadAsync();
        await dbContext.Entry(graph.Entry).Collection(e => e.EntryTags).LoadAsync();

        dbContext.Remove(graph.Entry);
        await dbContext.SaveChangesAsync();

        Assert.Single(await dbContext.Set<JournalEntryRecord>().ToListAsync());
        Assert.DoesNotContain(
            await dbContext.Set<JournalEntryTradeRecord>().ToListAsync(),
            l => l.JournalEntryId == graph.Entry.Id);
        Assert.Equal(2, await dbContext.Set<TradeRecord>().CountAsync());
        Assert.Equal(3, await dbContext.Set<TradeFillRecord>().CountAsync());
        Assert.Equal(1, await dbContext.Set<ConnectedAccountRecord>().CountAsync());
    }

    [Fact]
    public async Task DeletingUser_WithEntriesTradesAndConnectedAccount_CascadesAllOwnedRows()
    {
        await using var dbContext = CreateContext();
        var userId = Guid.NewGuid().ToString("N");
        var graph = await SeedGraphAsync(dbContext, userId);

        // Load owned graph so EF cascades tracked dependents as the database cascades would.
        await dbContext.Set<ConnectedAccountRecord>().Where(a => a.UserId == userId).ToListAsync();
        var trades = await dbContext.Set<TradeRecord>().Where(t => t.UserId == userId).ToListAsync();
        foreach (var trade in trades)
        {
            await dbContext.Entry(trade).Collection(t => t.Fills).LoadAsync();
            await dbContext.Entry(trade).Collection(t => t.EntryLinks).LoadAsync();
        }
        var entries = await dbContext.Set<JournalEntryRecord>().Where(e => e.UserId == userId).ToListAsync();
        foreach (var entry in entries)
        {
            await dbContext.Entry(entry).Collection(e => e.TradeLinks).LoadAsync();
            await dbContext.Entry(entry).Collection(e => e.Notes).LoadAsync();
            await dbContext.Entry(entry).Collection(e => e.Attachments).LoadAsync();
            await dbContext.Entry(entry).Collection(e => e.EntryTags).LoadAsync();
        }
        await dbContext.Set<JournalTagRecord>().Where(t => t.UserId == userId).ToListAsync();

        var user = await dbContext.Users.SingleAsync(u => u.Id == userId);
        Assert.NotNull(graph.Account);
        dbContext.Remove(user);
        await dbContext.SaveChangesAsync();

        Assert.Empty(await dbContext.Users.Where(u => u.Id == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<ConnectedAccountRecord>().Where(a => a.UserId == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<TradeRecord>().Where(t => t.UserId == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<TradeFillRecord>().ToListAsync());
        Assert.Empty(await dbContext.Set<JournalEntryRecord>().Where(e => e.UserId == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<JournalEntryTradeRecord>().ToListAsync());
        Assert.Empty(await dbContext.Set<JournalTagRecord>().Where(t => t.UserId == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<JournalEntryTagRecord>().ToListAsync());
        Assert.Empty(await dbContext.Set<JournalNoteRecord>().Where(n => n.UserId == userId).ToListAsync());
        Assert.Empty(await dbContext.Set<JournalAttachmentRecord>().Where(a => a.UserId == userId).ToListAsync());
    }

    private static async Task<SeedGraph> SeedGraphAsync(AppDbContext dbContext, string userId)
    {
        var now = new DateTime(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);
        var user = new User
        {
            Id = userId,
            FullName = "Journal Test User",
            Email = $"journal-{userId}@test.local",
            Role = "customer",
            CreatedAt = now,
            UpdatedAt = now
        };
        var account = new ConnectedAccountRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "mt5",
            Broker = "Test Broker",
            Server = "Test-Server",
            ExternalAccountId = "6010102",
            AccountMode = "live",
            Status = "active",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var trade1 = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ConnectedAccountId = account.Id,
            Platform = "mt5",
            Source = "bridge_sync",
            ExternalTradeId = "9001",
            Symbol = "XAUUSD",
            Direction = "buy",
            Volume = 1.5m,
            OpenPrice = 2000m,
            ClosePrice = 2010m,
            OpenedAtUtc = now.AddHours(-2),
            ClosedAtUtc = now.AddHours(-1),
            RealizedPnl = 1500m,
            Commission = -7.5m,
            Swap = 0m,
            Currency = "USD",
            RawPayload = "{\"position_id\":9001}",
            SchemaVersion = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var trade2 = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ConnectedAccountId = account.Id,
            Platform = "mt5",
            Source = "bridge_sync",
            ExternalTradeId = "9002",
            Symbol = "EURUSD",
            Direction = "sell",
            Volume = 2m,
            OpenPrice = 1.10m,
            ClosePrice = 1.09m,
            OpenedAtUtc = now.AddHours(-3),
            ClosedAtUtc = now.AddHours(-2),
            RealizedPnl = 200m,
            Currency = "USD",
            SchemaVersion = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var fills = new[]
        {
            new TradeFillRecord { Id = Guid.NewGuid(), TradeId = trade1.Id, ExternalFillId = "d1", FillKind = "entry", Volume = 1.5m, Price = 2000m, FilledAtUtc = trade1.OpenedAtUtc, CreatedAtUtc = now },
            new TradeFillRecord { Id = Guid.NewGuid(), TradeId = trade1.Id, ExternalFillId = "d2", FillKind = "exit", Volume = 0.5m, Price = 2005m, RealizedPnl = 250m, FilledAtUtc = now.AddMinutes(-90), CreatedAtUtc = now },
            new TradeFillRecord { Id = Guid.NewGuid(), TradeId = trade1.Id, ExternalFillId = "d3", FillKind = "exit", Volume = 1.0m, Price = 2010m, RealizedPnl = 1000m, FilledAtUtc = trade1.ClosedAtUtc!.Value, CreatedAtUtc = now }
        };
        var entry = new JournalEntryRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryKind = "trade",
            Title = "London breakout",
            Rating = 4,
            Summary = "Followed plan",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            TradeLinks =
            [
                new JournalEntryTradeRecord { JournalEntryId = default, TradeId = trade1.Id, CreatedAtUtc = now }
            ]
        };
        entry.TradeLinks[0].JournalEntryId = entry.Id;
        entry.Notes.Add(new JournalNoteRecord { Id = Guid.NewGuid(), JournalEntryId = entry.Id, UserId = userId, Body = "Waited for confirmation.", CreatedAtUtc = now, UpdatedAtUtc = now });
        entry.Attachments.Add(new JournalAttachmentRecord { Id = Guid.NewGuid(), JournalEntryId = entry.Id, UserId = userId, FileName = "chart.png", ContentType = "image/png", SizeBytes = 3, Content = [1, 2, 3], CreatedAtUtc = now });
        var tag = new JournalTagRecord { Id = Guid.NewGuid(), UserId = userId, Name = "London Breakout", NormalizedName = "london breakout", Kind = "setup", CreatedAtUtc = now };
        entry.EntryTags.Add(new JournalEntryTagRecord { JournalEntryId = entry.Id, TagId = tag.Id, CreatedAtUtc = now });

        var review = new JournalEntryRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryKind = "review",
            Title = "Weekly review",
            ReviewPeriod = "weekly",
            Summary = "Good discipline.",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        review.TradeLinks.Add(new JournalEntryTradeRecord { JournalEntryId = review.Id, TradeId = trade1.Id, CreatedAtUtc = now });
        review.TradeLinks.Add(new JournalEntryTradeRecord { JournalEntryId = review.Id, TradeId = trade2.Id, CreatedAtUtc = now });

        dbContext.Users.Add(user);
        dbContext.Set<ConnectedAccountRecord>().Add(account);
        dbContext.Set<TradeRecord>().AddRange(trade1, trade2);
        dbContext.Set<TradeFillRecord>().AddRange(fills);
        dbContext.Set<JournalTagRecord>().Add(tag);
        dbContext.Set<JournalEntryRecord>().AddRange(entry, review);
        await dbContext.SaveChangesAsync();

        return new SeedGraph(user, account, trade1, trade2, entry);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-schema-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private static IForeignKey ForeignKeyTo(IModel model, Type dependent, Type principal)
        => Assert.Single(
            model.FindEntityType(dependent)!.GetForeignKeys(),
            fk => fk.PrincipalEntityType.ClrType == principal);

    private sealed record SeedGraph(
        User User,
        ConnectedAccountRecord Account,
        TradeRecord Trade1,
        TradeRecord Trade2,
        JournalEntryRecord Entry);
}
