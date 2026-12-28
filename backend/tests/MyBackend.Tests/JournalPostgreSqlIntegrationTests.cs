using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.Journal.Infrastructure;
using Npgsql;
using Xunit;

namespace MyBackend.Tests;

/// <summary>
/// Real PostgreSQL integration tests for the Journal module schema and migration.
/// Creates an isolated temporary database per test run, applies all EF Core migrations
/// (including the unapplied AddJournalModule migration), and drops the temporary DB
/// afterward. The primary development database is never modified.
/// </summary>
/// <summary>
/// Custom xUnit Fact attribute that skips the test cleanly when no PostgreSQL
/// connection string is configured (via JOURNAL_TEST_POSTGRES_CONNECTION or
/// appsettings.Development.json).
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (JournalPostgreSqlIntegrationTests.TryResolveBaseConnectionString() is null)
        {
            Skip = "No PostgreSQL connection configured. Set JOURNAL_TEST_POSTGRES_CONNECTION to run real PostgreSQL integration tests.";
        }
    }
}

public sealed class JournalPostgreSqlIntegrationTests : IAsyncLifetime
{
    private readonly string? _adminConnectionString;
    private readonly string _testDatabaseName;
    private readonly string? _testConnectionString;

    public JournalPostgreSqlIntegrationTests()
    {
        _testDatabaseName = $"tradingclub_journal_test_{Guid.NewGuid():N}";
        var baseConn = TryResolveBaseConnectionString();
        if (baseConn is null)
        {
            return;
        }

        var adminBuilder = new NpgsqlConnectionStringBuilder(baseConn)
        {
            Database = "postgres",
            Pooling = false
        };
        _adminConnectionString = adminBuilder.ConnectionString;

        var testBuilder = new NpgsqlConnectionStringBuilder(baseConn)
        {
            Database = _testDatabaseName,
            Pooling = false
        };
        _testConnectionString = testBuilder.ConnectionString;
    }

    public async Task InitializeAsync()
    {
        if (_adminConnectionString is null || _testConnectionString is null)
        {
            return;
        }

        await using (var conn = new NpgsqlConnection(_adminConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{_testDatabaseName}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_adminConnectionString is null)
        {
            return;
        }

        try
        {
            await using var conn = new NpgsqlConnection(_adminConnectionString);
            await conn.OpenAsync();

            await using var terminate = conn.CreateCommand();
            terminate.CommandText = $"""
                SELECT pg_terminate_backend(pid)
                FROM pg_stat_activity
                WHERE datname = '{_testDatabaseName}' AND pid <> pg_backend_pid();
                """;
            await terminate.ExecuteNonQueryAsync();

            await using var drop = conn.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{_testDatabaseName}\";";
            await drop.ExecuteNonQueryAsync();
        }
        catch
        {
            // Best-effort cleanup of isolated temp DB.
        }
    }

    [PostgresFact]
    public async Task DeletingUser_WithEntriesTradesAndConnectedAccount_CascadesAllOwnedRows()
    {
        await using var db = CreateContext();
        var userId = Guid.NewGuid().ToString("N");
        await SeedGraphAsync(db, userId);

        await using var deleteDb = CreateContext();
        var deleted = await deleteDb.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {userId}");
        Assert.Equal(1, deleted);

        await using var verify = CreateContext();
        Assert.Equal(0, await verify.Users.CountAsync(u => u.Id == userId));
        Assert.Equal(0, await verify.Set<ConnectedAccountRecord>().CountAsync(a => a.UserId == userId));
        Assert.Equal(0, await verify.Set<TradeRecord>().CountAsync(t => t.UserId == userId));
        Assert.Equal(0, await verify.Set<TradeFillRecord>().CountAsync());
        Assert.Equal(0, await verify.Set<JournalEntryRecord>().CountAsync(e => e.UserId == userId));
        Assert.Equal(0, await verify.Set<JournalEntryTradeRecord>().CountAsync());
        Assert.Equal(0, await verify.Set<JournalTagRecord>().CountAsync(t => t.UserId == userId));
        Assert.Equal(0, await verify.Set<JournalEntryTagRecord>().CountAsync());
        Assert.Equal(0, await verify.Set<JournalNoteRecord>().CountAsync(n => n.UserId == userId));
        Assert.Equal(0, await verify.Set<JournalAttachmentRecord>().CountAsync(a => a.UserId == userId));
    }

    [PostgresFact]
    public async Task DeletingJournalEntry_LeavesLinkedTradesFillsAndAccountIntact()
    {
        await using var db = CreateContext();
        var graph = await SeedGraphAsync(db, Guid.NewGuid().ToString("N"));

        await using var deleteDb = CreateContext();
        var deleted = await deleteDb.Database.ExecuteSqlAsync($"DELETE FROM journal_entries WHERE id = {graph.EntryId}");
        Assert.Equal(1, deleted);

        await using var verify = CreateContext();
        Assert.Equal(0, await verify.Set<JournalEntryRecord>().CountAsync(e => e.Id == graph.EntryId));
        Assert.Equal(0, await verify.Set<JournalNoteRecord>().CountAsync(n => n.JournalEntryId == graph.EntryId));
        Assert.Equal(0, await verify.Set<JournalAttachmentRecord>().CountAsync(a => a.JournalEntryId == graph.EntryId));
        Assert.Equal(0, await verify.Set<JournalEntryTagRecord>().CountAsync(t => t.JournalEntryId == graph.EntryId));
        Assert.Equal(0, await verify.Set<JournalEntryTradeRecord>().CountAsync(l => l.JournalEntryId == graph.EntryId));
        Assert.Equal(1, await verify.Set<TradeRecord>().CountAsync(t => t.Id == graph.TradeId));
        Assert.Equal(1, await verify.Set<TradeFillRecord>().CountAsync(f => f.TradeId == graph.TradeId));
        Assert.Equal(1, await verify.Set<ConnectedAccountRecord>().CountAsync(a => a.Id == graph.AccountId));
    }

    [PostgresFact]
    public async Task DirectTradeDelete_WhileLinkedToJournalEntry_FailsAtCommit()
    {
        await using var db = CreateContext();
        var graph = await SeedGraphAsync(db, Guid.NewGuid().ToString("N"));

        await using var conn = new NpgsqlConnection(_testConnectionString!);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // Because FK_journal_entry_trades_trades_trade_id is DEFERRABLE INITIALLY DEFERRED,
        // DELETE executes inside the transaction and the FK violation triggers on COMMIT.
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM trades WHERE id = @id;";
            cmd.Parameters.AddWithValue("id", graph.TradeId);
            var rows = await cmd.ExecuteNonQueryAsync();
            Assert.Equal(1, rows);
        }

        var ex = await Assert.ThrowsAsync<PostgresException>(() => tx.CommitAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ex.SqlState);
        Assert.Equal("FK_journal_entry_trades_trades_trade_id", ex.ConstraintName);
    }

    [PostgresFact]
    public async Task UniqueIndexes_RejectDuplicates()
    {
        await using var db = CreateContext();
        var userId = Guid.NewGuid().ToString("N");
        var graph = await SeedGraphAsync(db, userId);
        var now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

        // 1. ux_connected_accounts_platform_server_external
        db.Set<ConnectedAccountRecord>().Add(new ConnectedAccountRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "mt5",
            Broker = "Other Broker",
            Server = "Test-Server",
            ExternalAccountId = "6010102",
            AccountMode = "live",
            Status = "active",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await AssertUniqueViolationAsync(db, "ux_connected_accounts_platform_server_external");

        // 2. ux_connected_accounts_key_hash
        db.Set<ConnectedAccountRecord>().Add(new ConnectedAccountRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "mt5",
            Broker = "Test Broker",
            Server = "Test-Server-2",
            ExternalAccountId = "6010103",
            AccountMode = "demo",
            KeyHash = "hash-abc-123",
            Status = "active",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await AssertUniqueViolationAsync(db, "ux_connected_accounts_key_hash");

        // 3. ux_trades_connected_account_external
        db.Set<TradeRecord>().Add(new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ConnectedAccountId = graph.AccountId,
            Platform = "mt5",
            Source = "bridge_sync",
            ExternalTradeId = "9001",
            Symbol = "EURUSD",
            Direction = "buy",
            Volume = 1m,
            OpenedAtUtc = now,
            SchemaVersion = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await AssertUniqueViolationAsync(db, "ux_trades_connected_account_external");

        // 4. ux_trade_fills_trade_external
        db.Set<TradeFillRecord>().Add(new TradeFillRecord
        {
            Id = Guid.NewGuid(),
            TradeId = graph.TradeId,
            ExternalFillId = "fill-1",
            FillKind = "entry",
            Volume = 1m,
            Price = 2000m,
            FilledAtUtc = now,
            CreatedAtUtc = now
        });
        await AssertUniqueViolationAsync(db, "ux_trade_fills_trade_external");

        // 5. ux_journal_tags_user_kind_normalized
        db.Set<JournalTagRecord>().Add(new JournalTagRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = "breakout",
            NormalizedName = "breakout",
            Kind = "setup",
            CreatedAtUtc = now
        });
        await AssertUniqueViolationAsync(db, "ux_journal_tags_user_kind_normalized");
    }

    [PostgresFact]
    public async Task CheckConstraints_RejectOutOfRangeRating_AndNonPositiveSizeBytes()
    {
        await using var db = CreateContext();
        var userId = Guid.NewGuid().ToString("N");
        var graph = await SeedGraphAsync(db, userId);
        var now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

        // rating = 0 and rating = 6 rejected
        foreach (short badRating in new short[] { 0, 6 })
        {
            db.Set<JournalEntryRecord>().Add(new JournalEntryRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                EntryKind = "trade",
                Title = "Bad rating",
                Rating = badRating,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            await AssertCheckViolationAsync(db, "CK_journal_entries_rating_range");
        }

        // size_bytes = 0 and size_bytes = -5 rejected
        foreach (var badSize in new[] { 0, -5 })
        {
            db.Set<JournalAttachmentRecord>().Add(new JournalAttachmentRecord
            {
                Id = Guid.NewGuid(),
                JournalEntryId = graph.EntryId,
                UserId = userId,
                FileName = "bad.png",
                ContentType = "image/png",
                SizeBytes = badSize,
                Content = [1],
                CreatedAtUtc = now
            });
            await AssertCheckViolationAsync(db, "CK_journal_attachments_size_bytes_positive");
        }

        // Boundary valid values (rating NULL, 1, 5; size_bytes = 1) succeed
        db.Set<JournalEntryRecord>().AddRange(
            new JournalEntryRecord { Id = Guid.NewGuid(), UserId = userId, EntryKind = "trade", Title = "Null rating", Rating = null, CreatedAtUtc = now, UpdatedAtUtc = now },
            new JournalEntryRecord { Id = Guid.NewGuid(), UserId = userId, EntryKind = "trade", Title = "Min rating", Rating = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            new JournalEntryRecord { Id = Guid.NewGuid(), UserId = userId, EntryKind = "trade", Title = "Max rating", Rating = 5, CreatedAtUtc = now, UpdatedAtUtc = now });
        db.Set<JournalAttachmentRecord>().Add(new JournalAttachmentRecord
        {
            Id = Guid.NewGuid(),
            JournalEntryId = graph.EntryId,
            UserId = userId,
            FileName = "tiny.png",
            ContentType = "image/png",
            SizeBytes = 1,
            Content = [42],
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync();
    }

    [PostgresFact]
    public async Task ManualTrade_OwnershipIsolationAndSoftDelete_OnPostgreSql()
    {
        await using var db = CreateContext();
        var ownerId = Guid.NewGuid().ToString("N");
        var otherId = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;

        db.Users.AddRange(
            new User { Id = ownerId, FullName = "Owner", Email = $"own-{ownerId}@test.local", Role = "customer", CreatedAt = now, UpdatedAt = now },
            new User { Id = otherId, FullName = "Other", Email = $"oth-{otherId}@test.local", Role = "customer", CreatedAt = now, UpdatedAt = now });
        await db.SaveChangesAsync();

        var service = new MyBackend.Modules.Journal.Application.JournalService(
            new EfJournalStore(db),
            TimeProvider.System);
        var req = new MyBackend.Modules.Journal.Api.Customer.UpsertManualTradeRequest(
            "XAUUSD", "buy", 1m, 2000m, null, now.AddHours(-1), null, 100m, null, null, "USD");

        var created = (await service.CreateManualTradeAsync(ownerId, req, CancellationToken.None)).Value!;

        // Other user gets NotFound on get/update/delete and empty list
        Assert.Null(await service.GetTradeAsync(otherId, created.Id, CancellationToken.None));
        Assert.Empty(await service.ListTradesAsync(otherId, null, null, null, 50, 0, CancellationToken.None));
        Assert.Equal(MyBackend.Modules.Journal.Application.JournalServiceStatus.NotFound,
            (await service.UpdateManualTradeAsync(otherId, created.Id, req, CancellationToken.None)).Status);
        Assert.Equal(MyBackend.Modules.Journal.Application.JournalServiceStatus.NotFound,
            await service.DeleteManualTradeAsync(otherId, created.Id, CancellationToken.None));

        // Owner soft-deletes -> hidden from list/get, row still exists in PostgreSQL
        Assert.Equal(MyBackend.Modules.Journal.Application.JournalServiceStatus.Ok,
            await service.DeleteManualTradeAsync(ownerId, created.Id, CancellationToken.None));
        Assert.Null(await service.GetTradeAsync(ownerId, created.Id, CancellationToken.None));
        Assert.Empty(await service.ListTradesAsync(ownerId, null, null, null, 50, 0, CancellationToken.None));

        var raw = await db.Set<TradeRecord>().AsNoTracking().SingleAsync(t => t.Id == created.Id);
        Assert.NotNull(raw.DeletedAtUtc);
    }

    private static async Task AssertUniqueViolationAsync(AppDbContext db, string expectedConstraint)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pg.SqlState);
        Assert.Equal(expectedConstraint, pg.ConstraintName);
        db.ChangeTracker.Clear();
    }

    private static async Task AssertCheckViolationAsync(AppDbContext db, string expectedConstraint)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pg.SqlState);
        Assert.Equal(expectedConstraint, pg.ConstraintName);
        db.ChangeTracker.Clear();
    }

    private async Task<SeedIds> SeedGraphAsync(AppDbContext db, string userId)
    {
        var now = new DateTime(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);
        var accountId = Guid.NewGuid();
        var tradeId = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var tagId = Guid.NewGuid();

        db.Users.Add(new User
        {
            Id = userId,
            FullName = "PG Journal Test User",
            Email = $"pg-journal-{userId}@test.local",
            Role = "customer",
            CreatedAt = now,
            UpdatedAt = now
        });
        db.Set<ConnectedAccountRecord>().Add(new ConnectedAccountRecord
        {
            Id = accountId,
            UserId = userId,
            Platform = "mt5",
            Broker = "Test Broker",
            Server = "Test-Server",
            ExternalAccountId = "6010102",
            AccountMode = "live",
            KeyHash = "hash-abc-123",
            Status = "active",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        db.Set<TradeRecord>().Add(new TradeRecord
        {
            Id = tradeId,
            UserId = userId,
            ConnectedAccountId = accountId,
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
        });
        db.Set<TradeFillRecord>().Add(new TradeFillRecord
        {
            Id = Guid.NewGuid(),
            TradeId = tradeId,
            ExternalFillId = "fill-1",
            FillKind = "entry",
            Volume = 1.5m,
            Price = 2000m,
            FilledAtUtc = now.AddHours(-2),
            CreatedAtUtc = now
        });
        db.Set<JournalTagRecord>().Add(new JournalTagRecord
        {
            Id = tagId,
            UserId = userId,
            Name = "Breakout",
            NormalizedName = "breakout",
            Kind = "setup",
            CreatedAtUtc = now
        });
        db.Set<JournalEntryRecord>().Add(new JournalEntryRecord
        {
            Id = entryId,
            UserId = userId,
            EntryKind = "trade",
            Title = "PG Breakout Entry",
            Rating = 4,
            Summary = "Clean entry.",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        db.Set<JournalEntryTradeRecord>().Add(new JournalEntryTradeRecord
        {
            JournalEntryId = entryId,
            TradeId = tradeId,
            CreatedAtUtc = now
        });
        db.Set<JournalEntryTagRecord>().Add(new JournalEntryTagRecord
        {
            JournalEntryId = entryId,
            TagId = tagId,
            CreatedAtUtc = now
        });
        db.Set<JournalNoteRecord>().Add(new JournalNoteRecord
        {
            Id = Guid.NewGuid(),
            JournalEntryId = entryId,
            UserId = userId,
            Body = "Followed the plan.",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        db.Set<JournalAttachmentRecord>().Add(new JournalAttachmentRecord
        {
            Id = Guid.NewGuid(),
            JournalEntryId = entryId,
            UserId = userId,
            FileName = "chart.png",
            ContentType = "image/png",
            SizeBytes = 3,
            Content = [1, 2, 3],
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new SeedIds(accountId, tradeId, entryId);
    }

    [PostgresFact]
    public async Task PerformanceAggregates_PostgreSql_EnforcesIsolationCurrenciesAndDateFilters()
    {
        await using var db = CreateContext();
        var userA = Guid.NewGuid().ToString("N");
        var userB = Guid.NewGuid().ToString("N");
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

        db.Users.AddRange(
            new User { Id = userA, Email = $"{userA}@example.com", PasswordHash = "hash", FullName = "User A" },
            new User { Id = userB, Email = $"{userB}@example.com", PasswordHash = "hash", FullName = "User B" });

        db.Set<TradeRecord>().AddRange(
            // User A USD winner: 100 - 5 = 95
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-5).AddHours(-1), ClosedAtUtc = now.AddDays(-5), RealizedPnl = 100m, Commission = -5m, Swap = 0m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A USD winner: 205
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-4).AddHours(-1), ClosedAtUtc = now.AddDays(-4), RealizedPnl = 205m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A USD loser: -100
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "EURUSD", Direction = "sell", Volume = 1m, OpenedAtUtc = now.AddDays(-3).AddHours(-1), ClosedAtUtc = now.AddDays(-3), RealizedPnl = -100m, Commission = 0m, Swap = 0m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A USD breakeven: 10 - 10 = 0
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "EURUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-2).AddHours(-1), ClosedAtUtc = now.AddDays(-2), RealizedPnl = 10m, Commission = -10m, Swap = 0m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A closed with null realized_pnl -> unscored
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "GBPUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-1).AddHours(-1), ClosedAtUtc = now.AddDays(-1), RealizedPnl = null, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A open trade -> openTrades (unaffected by period filter)
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "GBPUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-50), ClosedAtUtc = null, RealizedPnl = null, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A missing currency -> UNSPECIFIED
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-1).AddHours(-1), ClosedAtUtc = now.AddDays(-1), RealizedPnl = 50m, Currency = null, SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A outside 30d window
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-45).AddHours(-1), ClosedAtUtc = now.AddDays(-45), RealizedPnl = 500m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now },
            // User A soft-deleted -> excluded
            new TradeRecord { Id = Guid.NewGuid(), UserId = userA, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-1).AddHours(-1), ClosedAtUtc = now.AddDays(-1), RealizedPnl = 9999m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now, DeletedAtUtc = now },
            // User B -> isolated
            new TradeRecord { Id = Guid.NewGuid(), UserId = userB, Platform = "manual", Source = "manual", Symbol = "XAUUSD", Direction = "buy", Volume = 1m, OpenedAtUtc = now.AddDays(-1).AddHours(-1), ClosedAtUtc = now.AddDays(-1), RealizedPnl = 8888m, Currency = "USD", SchemaVersion = 1, CreatedAtUtc = now, UpdatedAtUtc = now });
        await db.SaveChangesAsync();

        var service = new MyBackend.Modules.Journal.Application.JournalService(
            new EfJournalStore(db),
            TimeProvider.System);

        var res = await service.GetPerformanceSummaryAsync(userA, "custom", now.AddDays(-30), now, null, null, null, CancellationToken.None);
        Assert.Equal(MyBackend.Modules.Journal.Application.JournalServiceStatus.Ok, res.Status);
        var summary = res.Value!;
        Assert.Equal(6, summary.ClosedCount);
        Assert.Equal(5, summary.ScoredTrades);
        Assert.Equal(1, summary.UnscoredTrades);
        Assert.Equal(1, summary.OpenTrades);

        var usd = summary.ByCurrency.Single(c => c.Currency == "USD");
        Assert.Equal(5, usd.ClosedCount);
        Assert.Equal(4, usd.ScoredTrades);
        Assert.Equal(1, usd.UnscoredTrades);
        Assert.Equal(2, usd.WinningTrades);
        Assert.Equal(1, usd.LosingTrades);
        Assert.Equal(1, usd.BreakevenTrades);
        Assert.Equal(66.67m, usd.WinRate);
        Assert.Equal(300m, usd.TotalWinPnl);
        Assert.Equal(-100m, usd.TotalLossPnl);
        Assert.Equal(200m, usd.TotalNetPnl);
        Assert.Equal(150m, usd.AverageWin);
        Assert.Equal(-100m, usd.AverageLoss);
        Assert.Equal(3m, usd.ProfitFactor);

        var unspecified = summary.ByCurrency.Single(c => c.Currency == "UNSPECIFIED");
        Assert.Equal(1, unspecified.ClosedCount);
        Assert.Equal(50m, unspecified.TotalWinPnl);
        Assert.Equal(50m, unspecified.TotalNetPnl);
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_testConnectionString ?? throw new InvalidOperationException("No PostgreSQL connection configured."))
            .Options;
        return new AppDbContext(options);
    }

    internal static string? TryResolveBaseConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("JOURNAL_TEST_POSTGRES_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv;
        }

        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "appsettings.Development.json"));
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(path).TrimStart('\uFEFF');
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var cs) &&
                cs.TryGetProperty("DefaultConnection", out var conn))
            {
                var value = conn.GetString();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private sealed record SeedIds(Guid AccountId, Guid TradeId, Guid EntryId);
}
