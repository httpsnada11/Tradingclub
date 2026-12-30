using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.FirstSteps.Infrastructure;
using MyBackend.Modules.StrategiesScanners.Application;
using MyBackend.Modules.StrategiesScanners.Infrastructure;
using Npgsql;
using Xunit;

namespace MyBackend.Tests;

public sealed class StrategiesScannersPostgreSqlIntegrationTests : IAsyncLifetime
{
    private readonly string? _adminConnectionString;
    private readonly string _testDatabaseName;
    private readonly string? _testConnectionString;

    public StrategiesScannersPostgreSqlIntegrationTests()
    {
        _testDatabaseName = $"tradingclub_strat_test_{Guid.NewGuid():N}";
        var baseConn = JournalPostgreSqlIntegrationTests.TryResolveBaseConnectionString();
        if (baseConn is null)
        {
            return;
        }

        _adminConnectionString = new NpgsqlConnectionStringBuilder(baseConn)
        {
            Database = "postgres",
            Pooling = false,
        }.ConnectionString;

        _testConnectionString = new NpgsqlConnectionStringBuilder(baseConn)
        {
            Database = _testDatabaseName,
            Pooling = false,
        }.ConnectionString;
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

        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(_adminConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"DROP DATABASE IF EXISTS \"{_testDatabaseName}\" WITH (FORCE);";
        await cmd.ExecuteNonQueryAsync();
    }

    [PostgresFact]
    public async Task Migration_AppliesCleanly_AndSeederIsIdempotent()
    {
        await using var db = CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var catalog = new InstrumentCatalogService(db, cache);
        var seeder = new InstrumentSeedService(db, catalog);

        var firstRun = await seeder.SeedAsync();
        var secondRun = await seeder.SeedAsync();

        Assert.True(firstRun >= 10);
        Assert.Equal(0, secondRun);

        var gold = await catalog.ResolveAsync("GOLD", "mt5", "Exness-Trial");
        Assert.NotNull(gold);
        Assert.Equal("XAUUSD", gold!.Instrument.CanonicalSymbol);
    }

    [PostgresFact]
    public async Task UniqueIndexes_AndCheckConstraints_EnforceIntegrity()
    {
        await using var db = CreateContext();
        var now = DateTime.UtcNow;

        var inst = new InstrumentRecord
        {
            Id = Guid.NewGuid(),
            CanonicalSymbol = "EURUSD",
            DisplayName = "Euro / US Dollar",
            AssetClass = "forex",
            BaseCurrency = "EUR",
            QuoteCurrency = "USD",
            Digits = 5,
            TickSize = 0.00001m,
            ContractSize = 100000m,
            LotMin = 0.01m,
            LotMax = 100m,
            LotStep = 0.01m,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Set<InstrumentRecord>().Add(inst);
        await db.SaveChangesAsync();

        var user = new User
        {
            Id = "u-strat-1",
            FullName = "Scanner User",
            Email = "scanner@test.local",
            Role = "customer",
        };
        db.Users.Add(user);
        db.Set<FirstStepsProgressRecord>().Add(new FirstStepsProgressRecord
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            StepId = "review_calendar",
            CompletedAtUtc = now,
        });
        await db.SaveChangesAsync();

        var badStrategy = new StrategyRecord
        {
            Id = Guid.NewGuid(),
            Code = "bad-tier",
            Name = "Bad Tier Strategy",
            Category = "momentum",
            Status = "draft",
            MinSubscriptionTier = "invalid-tier",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.Set<StrategyRecord>().Add(badStrategy);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        var dupStep = new FirstStepsProgressRecord
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            StepId = "review_calendar",
            CompletedAtUtc = now,
        };
        db.Set<FirstStepsProgressRecord>().Add(dupStep);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_testConnectionString!)
            .Options;
        return new AppDbContext(options);
    }
}
