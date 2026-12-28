using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Shared.Audit;

namespace MyBackend.Modules.Broker.Application;

public sealed record Mt5AccountDto(
    Guid Id,
    string Nickname,
    string ApiKeyPrefix,
    long? AccountLogin,
    string? BrokerServer,
    string AccountType,
    string Currency,
    int Leverage,
    decimal Balance,
    decimal Equity,
    decimal Margin,
    decimal FreeMargin,
    decimal FloatingProfit,
    bool IsActive,
    bool TerminalConnected,
    bool TradeAllowed,
    decimal MaxLotSize,
    string Status,
    DateTime? LastHeartbeatAtUtc,
    DateTime CreatedAtUtc);

public sealed record AdminMt5AccountDto(
    Guid Id,
    string UserId,
    string Nickname,
    string ApiKeyPrefix,
    long? AccountLogin,
    string? BrokerServer,
    string AccountType,
    string Currency,
    int Leverage,
    decimal Balance,
    decimal Equity,
    decimal Margin,
    decimal FreeMargin,
    decimal FloatingProfit,
    bool IsActive,
    bool TerminalConnected,
    bool TradeAllowed,
    decimal MaxLotSize,
    string Status,
    DateTime? LastHeartbeatAtUtc,
    DateTime CreatedAtUtc);

public sealed record PairingKeyResult(
    Mt5AccountDto Account,
    string ApiKey,
    string WebRequestUrl,
    string BridgeDownloadUrl);

public sealed record TradeCommandDto(
    Guid Id,
    string ClientOrderId,
    Guid Mt5AccountId,
    string Action,
    string Symbol,
    decimal? Volume,
    decimal? Price,
    decimal? StopLoss,
    decimal? TakeProfit,
    long? TargetTicket,
    string? Comment,
    string Status,
    int? Mt5Retcode,
    long? Mt5Ticket,
    decimal? ExecutedPrice,
    string? ErrorMessage,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc,
    DateTime? CompletedAtUtc,
    DateTime ExpiresAtUtc)
{
    public static TradeCommandDto FromEntity(TradeCommand c) => new(
        c.Id,
        c.ClientOrderId,
        c.Mt5AccountId,
        c.Action.ToString(),
        c.Symbol,
        c.Volume,
        c.Price,
        c.StopLoss,
        c.TakeProfit,
        c.TargetTicket,
        c.Comment,
        c.Status.ToString(),
        c.Mt5Retcode,
        c.Mt5Ticket,
        c.ExecutedPrice,
        c.ErrorMessage,
        c.CreatedAtUtc,
        c.SentAtUtc,
        c.CompletedAtUtc,
        c.ExpiresAtUtc);
}

public sealed record MarketBarDto(
    DateTime TimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

public sealed record AccountOverviewDto(
    Mt5AccountDto Account,
    decimal TotalRealizedPnl,
    int ClosedTradesCount,
    decimal WinRatePct,
    decimal? ProfitFactor,
    IReadOnlyList<OpenPosition> OpenPositions,
    IReadOnlyList<PendingOrder> PendingOrders,
    IReadOnlyList<SymbolQuote> Quotes,
    PreTradeTiltRiskDto TiltWarning,
    IReadOnlyList<ClosedTradeSummary> ClosedTrades,
    IReadOnlyList<TradeCommandDto> RecentCommands);

public sealed class Mt5AccountService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;
    private readonly IAuditLog _audit;

    public Mt5AccountService(AppDbContext db, TimeProvider clock, IAuditLog audit)
    {
        _db = db;
        _clock = clock;
        _audit = audit;
    }

    public Mt5AccountDto ToDto(Mt5Account account)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var status = Mt5AccountStatusCalculator.Compute(account.LastHeartbeatAtUtc, now);
        return new Mt5AccountDto(
            account.Id,
            account.Nickname,
            account.ApiKeyPrefix,
            account.AccountLogin,
            account.BrokerServer,
            account.AccountType.ToString(),
            account.Currency,
            account.Leverage,
            account.Balance,
            account.Equity,
            account.Margin,
            account.FreeMargin,
            account.FloatingProfit,
            account.IsActive,
            account.TerminalConnected,
            account.TradeAllowed,
            account.MaxLotSize,
            Mt5AccountStatusCalculator.ToWire(status),
            account.LastHeartbeatAtUtc,
            account.CreatedAtUtc);
    }

    public async Task<PairingKeyResult> CreatePairingSlotAsync(
        string userId,
        string? nickname,
        string apiBaseUrl,
        CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var generated = Mt5ApiKeyHelper.Generate();
        var hasActive = await _db.Mt5Accounts
            .AnyAsync(a => a.UserId == userId && a.IsActive && a.RevokedAtUtc == null, ct);

        var account = new Mt5Account
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Nickname = string.IsNullOrWhiteSpace(nickname) ? "My MT5 Account" : nickname.Trim()[..Math.Min(nickname.Trim().Length, 80)],
            ApiKeyHash = generated.HashHex,
            ApiKeyPrefix = generated.Prefix,
            Currency = "USD",
            AccountType = Mt5AccountType.Demo,
            IsActive = !hasActive,
            MaxLotSize = 10.0m,
            CreatedAtUtc = now,
        };

        _db.Mt5Accounts.Add(account);
        await _db.SaveChangesAsync(ct);

        _audit.Record(userId, "mt5.pairing_key.created", account.Id.ToString());

        var normalizedBase = apiBaseUrl.TrimEnd('/');
        return new PairingKeyResult(
            ToDto(account),
            generated.RawKey,
            normalizedBase,
            $"{normalizedBase}/api/accounts/mt5/bridge/download");
    }

    public async Task<IReadOnlyList<Mt5AccountDto>> ListForUserAsync(string userId, CancellationToken ct)
    {
        var rows = await _db.Mt5Accounts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.RevokedAtUtc == null)
            .OrderByDescending(a => a.IsActive)
            .ThenByDescending(a => a.LastHeartbeatAtUtc)
            .ThenByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return rows.Select(ToDto).ToList();
    }

    public async Task<Mt5AccountDto?> ActivateAsync(string userId, Guid accountId, CancellationToken ct)
    {
        var target = await _db.Mt5Accounts
            .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (target is null)
        {
            return null;
        }

        if (_db.Database.IsRelational())
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var others = await _db.Mt5Accounts
                .Where(a => a.UserId == userId && a.IsActive && a.Id != accountId)
                .ToListAsync(ct);
            foreach (var other in others)
            {
                other.IsActive = false;
            }
            target.IsActive = true;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        else
        {
            var others = await _db.Mt5Accounts
                .Where(a => a.UserId == userId && a.IsActive && a.Id != accountId)
                .ToListAsync(ct);
            foreach (var other in others)
            {
                other.IsActive = false;
            }
            target.IsActive = true;
            await _db.SaveChangesAsync(ct);
        }

        _audit.Record(userId, "mt5.account.activated", accountId.ToString());
        return ToDto(target);
    }

    public async Task<(Mt5AccountDto? Account, string? NewApiKey)> UpdateAsync(
        string userId,
        Guid accountId,
        string? nickname,
        decimal? maxLotSize,
        bool rotateKey,
        CancellationToken ct)
    {
        var account = await _db.Mt5Accounts
            .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (account is null)
        {
            return (null, null);
        }

        if (!string.IsNullOrWhiteSpace(nickname))
        {
            var trimmed = nickname.Trim();
            account.Nickname = trimmed[..Math.Min(trimmed.Length, 80)];
        }
        if (maxLotSize.HasValue)
        {
            account.MaxLotSize = Math.Clamp(maxLotSize.Value, 0.01m, 100.0m);
        }

        string? newRawKey = null;
        if (rotateKey)
        {
            var generated = Mt5ApiKeyHelper.Generate();
            account.ApiKeyHash = generated.HashHex;
            account.ApiKeyPrefix = generated.Prefix;
            newRawKey = generated.RawKey;
            _audit.Record(userId, "mt5.api_key.rotated", accountId.ToString());
        }

        await _db.SaveChangesAsync(ct);
        return (ToDto(account), newRawKey);
    }

    public async Task<bool> DisconnectAsync(string userId, Guid accountId, CancellationToken ct)
    {
        var account = await _db.Mt5Accounts
            .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (account is null)
        {
            return false;
        }

        var wasActive = account.IsActive;
        account.IsActive = false;
        account.TradeAllowed = false;
        account.RevokedAtUtc = _clock.GetUtcNow().UtcDateTime;
        // Scramble hash on revoke so old token can never match even theoretically.
        account.ApiKeyHash = Mt5ApiKeyHelper.Generate().HashHex;

        if (wasActive)
        {
            var replacement = await _db.Mt5Accounts
                .Where(a => a.UserId == userId && a.Id != accountId && a.RevokedAtUtc == null)
                .OrderByDescending(a => a.LastHeartbeatAtUtc)
                .FirstOrDefaultAsync(ct);
            if (replacement is not null)
            {
                replacement.IsActive = true;
            }
        }

        await _db.SaveChangesAsync(ct);
        _audit.Record(userId, "mt5.account.disconnected", accountId.ToString());
        return true;
    }

    public async Task<AccountOverviewDto?> GetOverviewAsync(
        string userId,
        Guid accountId,
        CancellationToken ct)
    {
        var account = await _db.Mt5Accounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (account is null)
        {
            return null;
        }

        var positions = await _db.Mt5OpenPositions
            .AsNoTracking()
            .Where(p => p.Mt5AccountId == accountId)
            .OrderByDescending(p => p.OpenedAtUtc)
            .ToListAsync(ct);

        var pendingOrders = await _db.Mt5PendingOrders
            .AsNoTracking()
            .Where(o => o.Mt5AccountId == accountId)
            .OrderByDescending(o => o.PlacedAtUtc)
            .ToListAsync(ct);

        var quotes = await _db.Mt5SymbolQuotes
            .AsNoTracking()
            .Where(q => q.Mt5AccountId == accountId)
            .OrderBy(q => q.Symbol)
            .ToListAsync(ct);

        var deals = await _db.Mt5TradeDeals
            .AsNoTracking()
            .Where(d => d.Mt5AccountId == accountId)
            .OrderByDescending(d => d.DealTimeUtc)
            .Take(500)
            .ToListAsync(ct);

        var recentCommandEntities = await _db.Mt5TradeCommands
            .AsNoTracking()
            .Where(c => c.Mt5AccountId == accountId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(25)
            .ToListAsync(ct);
        var recentCommands = recentCommandEntities.Select(TradeCommandDto.FromEntity).ToList();

        var closed = TradePairingService.PairClosedTrades(deals);
        var tiltWarning = TiltRiskEvaluator.Evaluate(closed, _clock.GetUtcNow().UtcDateTime);
        var totalPnl = Math.Round(closed.Sum(t => t.NetPnl), 2, MidpointRounding.AwayFromZero);
        var wins = closed.Count(t => t.NetPnl > 0m);
        var grossProfit = closed.Where(t => t.NetPnl > 0m).Sum(t => t.NetPnl);
        var grossLoss = Math.Abs(closed.Where(t => t.NetPnl < 0m).Sum(t => t.NetPnl));
        var winRate = closed.Count > 0 ? Math.Round((decimal)wins / closed.Count * 100m, 2) : 0m;
        decimal? profitFactor = grossLoss > 0m ? Math.Round(grossProfit / grossLoss, 2) : null;

        return new AccountOverviewDto(
            ToDto(account),
            totalPnl,
            closed.Count,
            winRate,
            profitFactor,
            positions,
            pendingOrders,
            quotes,
            tiltWarning,
            closed,
            recentCommands);
    }

    public async Task<PreTradeTiltRiskDto?> GetRiskCheckAsync(
        string userId,
        Guid accountId,
        decimal? proposedVolume,
        CancellationToken ct)
    {
        var exists = await _db.Mt5Accounts
            .AsNoTracking()
            .AnyAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (!exists)
        {
            return null;
        }

        var deals = await _db.Mt5TradeDeals
            .AsNoTracking()
            .Where(d => d.Mt5AccountId == accountId)
            .OrderByDescending(d => d.DealTimeUtc)
            .Take(200)
            .ToListAsync(ct);

        var closed = TradePairingService.PairClosedTrades(deals);
        return TiltRiskEvaluator.Evaluate(closed, _clock.GetUtcNow().UtcDateTime, proposedVolume);
    }

    public async Task<IReadOnlyList<MarketBarDto>?> GetBarsAsync(
        string userId,
        Guid accountId,
        string symbol,
        string timeframe,
        int limit,
        CancellationToken ct)
    {
        var owns = await _db.Mt5Accounts
            .AsNoTracking()
            .AnyAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (!owns)
        {
            return null;
        }

        var sym = string.IsNullOrWhiteSpace(symbol) ? "EURUSD" : symbol.Trim().ToUpperInvariant();
        var tf = string.IsNullOrWhiteSpace(timeframe) ? "H1" : timeframe.Trim().ToUpperInvariant();
        var take = Math.Clamp(limit, 10, 300);

        var rows = await _db.Mt5MarketBars
            .AsNoTracking()
            .Where(b => b.Symbol == sym && b.Timeframe == tf)
            .OrderByDescending(b => b.BarTimeUtc)
            .Take(take)
            .ToListAsync(ct);

        rows.Reverse();
        return rows.Select(b => new MarketBarDto(
            DateTime.SpecifyKind(b.BarTimeUtc, DateTimeKind.Utc),
            b.Open,
            b.High,
            b.Low,
            b.Close,
            b.Volume)).ToList();
    }

    public async Task<IReadOnlyList<AdminMt5AccountDto>> ListAllForAdminAsync(CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var rows = await _db.Mt5Accounts
            .AsNoTracking()
            .Where(a => a.RevokedAtUtc == null)
            .OrderByDescending(a => a.LastHeartbeatAtUtc)
            .Take(200)
            .ToListAsync(ct);

        return rows.Select(a =>
        {
            var status = Mt5AccountStatusCalculator.Compute(a.LastHeartbeatAtUtc, now);
            return new AdminMt5AccountDto(
                a.Id,
                a.UserId,
                a.Nickname,
                a.ApiKeyPrefix,
                a.AccountLogin,
                a.BrokerServer,
                a.AccountType.ToString(),
                a.Currency,
                a.Leverage,
                a.Balance,
                a.Equity,
                a.Margin,
                a.FreeMargin,
                a.FloatingProfit,
                a.IsActive,
                a.TerminalConnected,
                a.TradeAllowed,
                a.MaxLotSize,
                Mt5AccountStatusCalculator.ToWire(status),
                a.LastHeartbeatAtUtc,
                a.CreatedAtUtc);
        }).ToList();
    }
}
