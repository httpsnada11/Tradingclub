using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class JournalPerformanceTests
{
    [Fact]
    public async Task Summary_SeparatesCurrencies_ExcludesBreakevenFromWinRate_AndComputesProfitFactor()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

        db.Set<TradeRecord>().AddRange(
            // USD winner: 100 - 5 - 0 = 95
            Trade(userId, "XAUUSD", "USD", now.AddDays(-5), 100m, -5m, 0m),
            // USD winner: 205 - 0 - 0 = 205
            Trade(userId, "XAUUSD", "USD", now.AddDays(-4), 205m, null, null),
            // USD loser: -100 - 0 - 0 = -100
            Trade(userId, "EURUSD", "USD", now.AddDays(-3), -100m, 0m, 0m),
            // USD breakeven: 10 - 10 = 0
            Trade(userId, "EURUSD", "USD", now.AddDays(-2), 10m, -10m, 0m),
            // USD unscored (open)
            Trade(userId, "GBPUSD", "USD", null, null, null, null),
            // Missing currency -> UNSPECIFIED
            Trade(userId, "XAUUSD", null, now.AddDays(-1), 50m, 0m, 0m),
            // Soft-deleted -> excluded
            Trade(userId, "XAUUSD", "USD", now.AddDays(-1), 9999m, 0m, 0m, deletedAt: now),
            // Other user -> excluded
            Trade("user-b", "XAUUSD", "USD", now.AddDays(-1), 8888m, 0m, 0m));
        await db.SaveChangesAsync();

        var service = new JournalService(new EfJournalStore(db), TimeProvider.System);
        var res = await service.GetPerformanceSummaryAsync(userId, null, null, null, null, null, null, CancellationToken.None);

        Assert.Equal(JournalServiceStatus.Ok, res.Status);
        var summary = res.Value!;
        Assert.Equal(5, summary.ClosedCount);
        Assert.Equal(5, summary.ScoredTrades);
        Assert.Equal(0, summary.UnscoredTrades);
        Assert.Equal(1, summary.OpenTrades);
        Assert.Equal(2, summary.ByCurrency.Count);

        var unspecified = summary.ByCurrency.Single(c => c.Currency == "UNSPECIFIED");
        Assert.Equal(1, unspecified.ClosedCount);
        Assert.Equal(50m, unspecified.TotalWinPnl);
        Assert.Equal(0m, unspecified.TotalLossPnl);
        Assert.Equal(50m, unspecified.TotalNetPnl);
        Assert.Equal(100m, unspecified.WinRate);
        Assert.Null(unspecified.ProfitFactor);

        var usd = summary.ByCurrency.Single(c => c.Currency == "USD");
        Assert.Equal(4, usd.ClosedCount);
        Assert.Equal(4, usd.ScoredTrades);
        Assert.Equal(0, usd.UnscoredTrades);
        Assert.Equal(2, usd.WinningTrades);
        Assert.Equal(1, usd.LosingTrades);
        Assert.Equal(1, usd.BreakevenTrades);
        // 2 / (2 + 1) * 100 = 66.67 (breakeven excluded)
        Assert.Equal(66.67m, usd.WinRate);
        Assert.Equal(300m, usd.TotalWinPnl);
        Assert.Equal(-100m, usd.TotalLossPnl);
        Assert.Equal(200m, usd.TotalNetPnl);
        Assert.Equal(150m, usd.AverageWin);
        Assert.Equal(-100m, usd.AverageLoss);
        Assert.Equal(3m, usd.ProfitFactor);
    }

    [Fact]
    public async Task SymbolPerformance_GroupsBySymbolAndCurrency_AndSupportsPeriods()
    {
        await using var db = CreateDb();
        var userId = "user-a";
        var fixedNow = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

        db.Set<TradeRecord>().AddRange(
            Trade(userId, "XAUUSD", "USD", fixedNow.UtcDateTime.AddDays(-10), 100m, 0m, 0m),
            Trade(userId, "XAUUSD", "EUR", fixedNow.UtcDateTime.AddDays(-10), 200m, 0m, 0m),
            Trade(userId, "XAUUSD", "USD", fixedNow.UtcDateTime.AddDays(-45), 50m, 0m, 0m));
        await db.SaveChangesAsync();

        var service = new JournalService(new EfJournalStore(db), new FixedTimeProvider(fixedNow));
        var res30 = await service.GetSymbolPerformanceAsync(userId, "30d", null, null, null, null, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.Ok, res30.Status);
        Assert.Equal(2, res30.Value!.Count);
        Assert.Equal(100m, res30.Value.Single(s => s.Currency == "USD").TotalNetPnl);
        Assert.Equal(200m, res30.Value.Single(s => s.Currency == "EUR").TotalNetPnl);

        var badPeriod = await service.GetPerformanceSummaryAsync(userId, "7d", null, null, null, null, null, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badPeriod.Status);
        Assert.Contains("period", badPeriod.Errors!.Keys);

        var badRange = await service.GetPerformanceSummaryAsync(userId, "custom", fixedNow.UtcDateTime, fixedNow.UtcDateTime.AddDays(-1), null, null, null, CancellationToken.None);
        Assert.Equal(JournalServiceStatus.ValidationFailed, badRange.Status);
        Assert.Contains("toUtc", badRange.Errors!.Keys);
    }

    private static TradeRecord Trade(
        string userId,
        string symbol,
        string? currency,
        DateTime? closedAtUtc,
        decimal? realizedPnl,
        decimal? commission,
        decimal? swap,
        DateTime? deletedAt = null)
    {
        var opened = closedAtUtc?.AddHours(-1) ?? new DateTime(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc);
        return new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = "manual",
            Source = "manual",
            Symbol = symbol,
            Direction = "buy",
            Volume = 1m,
            OpenedAtUtc = opened,
            ClosedAtUtc = closedAtUtc,
            RealizedPnl = realizedPnl,
            Commission = commission,
            Swap = swap,
            Currency = currency,
            CreatedAtUtc = opened,
            UpdatedAtUtc = opened,
            DeletedAtUtc = deletedAt
        };
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-performance-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
