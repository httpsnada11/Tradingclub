using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Npgsql;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalPostgreSqlConcurrencyTests : IAsyncLifetime
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01];

    private string? _adminConnectionString;
    private string? _testDbName;
    private string? _testConnectionString;

    public async Task InitializeAsync()
    {
        var baseConn = JournalPostgreSqlIntegrationTests.TryResolveBaseConnectionString();
        if (string.IsNullOrWhiteSpace(baseConn))
        {
            return;
        }

        var builder = new NpgsqlConnectionStringBuilder(baseConn);
        _testDbName = $"tradingclub_journal_conc_{Guid.NewGuid():N}";
        _adminConnectionString = new NpgsqlConnectionStringBuilder(baseConn) { Database = "postgres" }.ConnectionString;
        _testConnectionString = new NpgsqlConnectionStringBuilder(baseConn) { Database = _testDbName }.ConnectionString;

        await using (var adminConn = new NpgsqlConnection(_adminConnectionString))
        {
            await adminConn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"""CREATE DATABASE "{_testDbName}";""", adminConn);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_adminConnectionString) || string.IsNullOrWhiteSpace(_testDbName))
        {
            return;
        }

        NpgsqlConnection.ClearAllPools();
        await using var adminConn = new NpgsqlConnection(_adminConnectionString);
        await adminConn.OpenAsync();
        await using var terminate = new NpgsqlCommand(
            $"""
             SELECT pg_terminate_backend(pid)
             FROM pg_stat_activity
             WHERE datname = '{_testDbName}' AND pid <> pg_backend_pid();
             """,
            adminConn);
        await terminate.ExecuteNonQueryAsync();

        await using var drop = new NpgsqlCommand($"""DROP DATABASE IF EXISTS "{_testDbName}";""", adminConn);
        await drop.ExecuteNonQueryAsync();
    }

    [PostgresFact]
    public async Task ConcurrentLinkTrade_OnTradeEntry_AllowsAtMostOneLink()
    {
        var userId = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        Guid entryId, t1Id, t2Id;

        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            var entry = NewEntry(userId, "trade", "Trade entry", now);
            var t1 = NewTrade(userId, "XAUUSD", now);
            var t2 = NewTrade(userId, "EURUSD", now);
            entryId = entry.Id;
            t1Id = t1.Id;
            t2Id = t2.Id;
            setup.Set<JournalEntryRecord>().Add(entry);
            setup.Set<TradeRecord>().AddRange(t1, t2);
            await setup.SaveChangesAsync();
        }

        using var barrier = new Barrier(2);
        var tasks = new[] { t1Id, t2Id }.Select(tradeId => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new JournalService(new EfJournalStore(ctx), TimeProvider.System);
            barrier.SignalAndWait();
            return await svc.LinkTradeAsync(userId, entryId, tradeId, CancellationToken.None);
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Ok));
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.ValidationFailed));

        await using var verify = CreateContext();
        Assert.Equal(1, await verify.Set<JournalEntryTradeRecord>().CountAsync(l => l.JournalEntryId == entryId));
    }

    [PostgresFact]
    public async Task ConcurrentAttachmentUploads_AtNineExisting_AllowsExactlyOneMore()
    {
        var userId = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        Guid entryId;

        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            var entry = NewEntry(userId, "trade", "Att entry", now);
            entryId = entry.Id;
            setup.Set<JournalEntryRecord>().Add(entry);
            for (var i = 0; i < 9; i++)
            {
                setup.Set<JournalAttachmentRecord>().Add(new JournalAttachmentRecord
                {
                    Id = Guid.NewGuid(),
                    JournalEntryId = entryId,
                    UserId = userId,
                    FileName = $"seed-{i}.png",
                    ContentType = "image/png",
                    SizeBytes = PngBytes.Length,
                    Content = PngBytes,
                    CreatedAtUtc = now
                });
            }
            await setup.SaveChangesAsync();
        }

        using var barrier = new Barrier(2);
        var tasks = Enumerable.Range(0, 2).Select(i => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new JournalService(new EfJournalStore(ctx), TimeProvider.System);
            barrier.SignalAndWait();
            return await svc.CreateAttachmentAsync(userId, entryId, $"race-{i}.png", "image/png", PngBytes, CancellationToken.None);
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Ok));
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Conflict));

        await using var verify = CreateContext();
        Assert.Equal(10, await verify.Set<JournalAttachmentRecord>().CountAsync(a => a.JournalEntryId == entryId));
    }

    [PostgresFact]
    public async Task ConcurrentCreateTag_IdenticalRequests_OneSucceedsOneConflicts()
    {
        var userId = Guid.NewGuid().ToString("N");
        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            await setup.SaveChangesAsync();
        }

        using var barrier = new Barrier(2);
        var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new JournalService(new EfJournalStore(ctx), TimeProvider.System);
            barrier.SignalAndWait();
            return await svc.CreateTagAsync(userId, new UpsertJournalTagRequest("Breakout", "setup", "#10B981"), CancellationToken.None);
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Ok));
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Conflict));

        await using var verify = CreateContext();
        Assert.Equal(1, await verify.Set<JournalTagRecord>().CountAsync(t => t.UserId == userId));
    }

    [PostgresFact]
    public async Task ConcurrentAssignTag_IdenticalRequests_OneSucceedsOneConflicts()
    {
        var userId = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        Guid entryId, tagId;

        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            var entry = NewEntry(userId, "trade", "Tag entry", now);
            var tag = new JournalTagRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = "A+",
                NormalizedName = "a+",
                Kind = "setup",
                CreatedAtUtc = now
            };
            entryId = entry.Id;
            tagId = tag.Id;
            setup.Set<JournalEntryRecord>().Add(entry);
            setup.Set<JournalTagRecord>().Add(tag);
            await setup.SaveChangesAsync();
        }

        using var barrier = new Barrier(2);
        var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new JournalService(new EfJournalStore(ctx), TimeProvider.System);
            barrier.SignalAndWait();
            return await svc.AssignTagAsync(userId, entryId, tagId, CancellationToken.None);
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Ok));
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Conflict));

        await using var verify = CreateContext();
        Assert.Equal(1, await verify.Set<JournalEntryTagRecord>().CountAsync(l => l.JournalEntryId == entryId && l.TagId == tagId));
    }

    [PostgresFact]
    public async Task ConcurrentLinkTrade_IdenticalRequests_OneSucceedsOneConflicts()
    {
        var userId = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        Guid entryId, tradeId;

        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            var entry = NewEntry(userId, "review", "Review entry", now);
            var trade = NewTrade(userId, "XAUUSD", now);
            entryId = entry.Id;
            tradeId = trade.Id;
            setup.Set<JournalEntryRecord>().Add(entry);
            setup.Set<TradeRecord>().Add(trade);
            await setup.SaveChangesAsync();
        }

        using var barrier = new Barrier(2);
        var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new JournalService(new EfJournalStore(ctx), TimeProvider.System);
            barrier.SignalAndWait();
            return await svc.LinkTradeAsync(userId, entryId, tradeId, CancellationToken.None);
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Ok));
        Assert.Equal(1, results.Count(r => r.Status == JournalServiceStatus.Conflict));

        await using var verify = CreateContext();
        Assert.Equal(1, await verify.Set<JournalEntryTradeRecord>().CountAsync(l => l.JournalEntryId == entryId && l.TradeId == tradeId));
    }

    [PostgresFact]
    public async Task ReplaceEntryTrades_RollsBackOnInvalidOrCrossUser_AndPreservesSoftDeletedLink()
    {
        var userA = Guid.NewGuid().ToString("N");
        var userB = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        Guid entryId, tradeA1, tradeA2, tradeB;

        await using (var setup = CreateContext())
        {
            setup.Users.AddRange(NewUser(userA), NewUser(userB));
            var entry = NewEntry(userA, "review", "Replace test", now);
            var tA1 = NewTrade(userA, "XAUUSD", now);
            var tA2 = NewTrade(userA, "EURUSD", now);
            var tB = NewTrade(userB, "GBPUSD", now);
            entryId = entry.Id;
            tradeA1 = tA1.Id;
            tradeA2 = tA2.Id;
            tradeB = tB.Id;
            setup.Set<JournalEntryRecord>().Add(entry);
            setup.Set<TradeRecord>().AddRange(tA1, tA2, tB);
            setup.Set<JournalEntryTradeRecord>().Add(new JournalEntryTradeRecord { JournalEntryId = entryId, TradeId = tradeA1, CreatedAtUtc = now });
            await setup.SaveChangesAsync();
        }

        await using var db = CreateContext();
        var svc = new JournalService(new EfJournalStore(db), TimeProvider.System);

        // Cross-user trade ID rejected and previous link preserved
        var cross = await svc.ReplaceEntryTradesAsync(userA, entryId, [tradeA2, tradeB], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, cross.Status);
        Assert.Equal([tradeA1], await db.Set<JournalEntryTradeRecord>().Where(l => l.JournalEntryId == entryId).Select(l => l.TradeId).ToListAsync());

        // Missing trade ID rejected and previous link preserved
        var missing = await svc.ReplaceEntryTradesAsync(userA, entryId, [tradeA2, Guid.NewGuid()], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, missing.Status);
        Assert.Equal([tradeA1], await db.Set<JournalEntryTradeRecord>().Where(l => l.JournalEntryId == entryId).Select(l => l.TradeId).ToListAsync());

        // Soft-delete tradeA1, replace keeping tradeA1 + adding tradeA2 -> tradeA1 link survives
        var del = await svc.DeleteManualTradeAsync(userA, tradeA1, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, del);

        var ok = await svc.ReplaceEntryTradesAsync(userA, entryId, [tradeA1, tradeA2], CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, ok.Status);
        Assert.Equal(2, await db.Set<JournalEntryTradeRecord>().CountAsync(l => l.JournalEntryId == entryId));
    }

    [PostgresFact]
    public async Task PerformanceCustomRange_PostgreSql_ValidatesBoundsAnd366DayMax()
    {
        var userId = Guid.NewGuid().ToString("N");
        var now = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

        await using (var setup = CreateContext())
        {
            setup.Users.Add(NewUser(userId));
            await setup.SaveChangesAsync();
        }

        await using var db = CreateContext();
        var svc = new JournalService(new EfJournalStore(db), new FixedTimeProvider(now));

        Assert.Equal(JournalServiceStatus.ValidationFailed, (await svc.GetPerformanceSummaryAsync(userId, "custom", null, now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await svc.GetPerformanceSummaryAsync(userId, "custom", now.UtcDateTime.AddDays(-10), null, null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await svc.GetPerformanceSummaryAsync(userId, "custom", now.UtcDateTime.AddDays(-1), now.UtcDateTime.AddDays(-2), null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await svc.GetPerformanceSummaryAsync(userId, "custom", now.UtcDateTime.AddDays(-1), now.UtcDateTime.AddDays(1), null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.ValidationFailed, (await svc.GetPerformanceSummaryAsync(userId, "custom", now.UtcDateTime.AddDays(-367), now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
        Assert.Equal(JournalServiceStatus.Ok, (await svc.GetPerformanceSummaryAsync(userId, "custom", now.UtcDateTime.AddDays(-366), now.UtcDateTime, null, null, null, CancellationToken.None)).Status);
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_testConnectionString ?? throw new InvalidOperationException("No PostgreSQL connection configured."))
            .Options;
        return new AppDbContext(options);
    }

    private static User NewUser(string id) => new() { Id = id, Email = $"{id}@example.com", PasswordHash = "hash", FullName = "Test User" };

    private static JournalEntryRecord NewEntry(string userId, string kind, string title, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        EntryKind = kind,
        Title = title,
        ReviewPeriod = kind == "review" ? "daily" : null,
        PeriodStartUtc = kind == "review" ? now.AddDays(-1) : null,
        PeriodEndUtc = kind == "review" ? now : null,
        CreatedAtUtc = now,
        UpdatedAtUtc = now
    };

    private static TradeRecord NewTrade(string userId, string symbol, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Platform = "manual",
        Source = "manual",
        Symbol = symbol,
        Direction = "buy",
        Volume = 1m,
        OpenedAtUtc = now,
        SchemaVersion = 1,
        CreatedAtUtc = now,
        UpdatedAtUtc = now
    };

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
