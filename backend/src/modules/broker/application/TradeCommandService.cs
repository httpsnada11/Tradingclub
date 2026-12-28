using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Shared.Audit;

namespace MyBackend.Modules.Broker.Application;

public sealed record PlaceOrderRequest(
    string ClientOrderId,
    string Action,
    string Symbol,
    decimal? Volume,
    decimal? Price,
    decimal? StopLoss,
    decimal? TakeProfit,
    long? TargetTicket,
    string? Comment,
    bool ConfirmLive = false);

public sealed record CommandResultPayload(
    bool Success,
    int Retcode,
    long? Ticket,
    decimal? ExecutedPrice,
    string? ErrorMessage);

public sealed record PendingCommandWireDto(
    Guid CommandId,
    string Action,
    string Symbol,
    decimal? Volume,
    decimal? Price,
    decimal? StopLoss,
    decimal? TakeProfit,
    long? TargetTicket,
    string? Comment);

public sealed record CommandOutcome(bool Ok, int StatusCode, string? ErrorCode, string? Message, TradeCommand? Command);

public sealed partial class TradeCommandService
{
    private const int MarketOrderTtlSeconds = 15;
    private const int NonMarketOrderTtlSeconds = 60;

    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;
    private readonly IAuditLog _audit;

    public TradeCommandService(AppDbContext db, TimeProvider clock, IAuditLog audit)
    {
        _db = db;
        _clock = clock;
        _audit = audit;
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]{2,20}$")]
    private static partial Regex SymbolRegex();

    public async Task<CommandOutcome> CreateCommandAsync(
        string userId,
        Guid accountId,
        PlaceOrderRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ClientOrderId) || req.ClientOrderId.Length > 80)
        {
            return new CommandOutcome(false, 400, "INVALID_CLIENT_ORDER_ID", "clientOrderId is required (max 80 chars).", null);
        }

        // Idempotency: return existing command if clientOrderId was already submitted for this user & account.
        var existing = await _db.Mt5TradeCommands
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientOrderId == req.ClientOrderId.Trim(), ct);
        if (existing is not null)
        {
            if (existing.UserId != userId || existing.Mt5AccountId != accountId)
            {
                return new CommandOutcome(false, 409, "CLIENT_ORDER_ID_CONFLICT", "clientOrderId is already used.", null);
            }
            return new CommandOutcome(true, 200, null, null, existing);
        }

        var account = await _db.Mt5Accounts
            .FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
        if (account is null)
        {
            return new CommandOutcome(false, 404, "ACCOUNT_NOT_FOUND", "MT5 account not found.", null);
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        var connStatus = Mt5AccountStatusCalculator.Compute(account.LastHeartbeatAtUtc, now);
        if (connStatus != Mt5ConnectionStatus.Running)
        {
            return new CommandOutcome(
                false,
                409,
                "ACCOUNT_NOT_RUNNING",
                $"Cannot send orders while MT5 account is {Mt5AccountStatusCalculator.ToWire(connStatus)}.",
                null);
        }

        if (!account.TradeAllowed)
        {
            return new CommandOutcome(
                false,
                409,
                "ALGO_TRADING_DISABLED",
                "Algo Trading is disabled in MT5. Enable it on the MT5 toolbar and EA settings.",
                null);
        }

        if (!Enum.TryParse<TradeCommandAction>(req.Action?.Trim(), ignoreCase: true, out var action))
        {
            return new CommandOutcome(false, 400, "INVALID_ACTION", $"Unsupported action '{req.Action}'.", null);
        }

        var symbol = (req.Symbol ?? string.Empty).Trim().ToUpperInvariant();
        if (action is not (TradeCommandAction.CANCEL_ORDER or TradeCommandAction.MODIFY_POSITION or TradeCommandAction.CLOSE_POSITION)
            && !SymbolRegex().IsMatch(symbol))
        {
            return new CommandOutcome(false, 400, "INVALID_SYMBOL", "Valid symbol format is required (e.g. XAUUSD, EURUSD).", null);
        }

        // Live Real-account guardrail.
        if (account.AccountType == Mt5AccountType.Real && !req.ConfirmLive)
        {
            return new CommandOutcome(
                false,
                400,
                "LIVE_CONFIRMATION_REQUIRED",
                "Real account orders require explicit confirmLive=true.",
                null);
        }

        // Action-specific validation.
        switch (action)
        {
            case TradeCommandAction.MARKET_BUY:
            case TradeCommandAction.MARKET_SELL:
                if (!req.Volume.HasValue || req.Volume.Value <= 0m)
                {
                    return new CommandOutcome(false, 400, "INVALID_VOLUME", "Volume must be greater than 0.", null);
                }
                if (req.Volume.Value > account.MaxLotSize)
                {
                    return new CommandOutcome(
                        false,
                        400,
                        "VOLUME_EXCEEDS_LIMIT",
                        $"Volume exceeds account safety limit ({account.MaxLotSize} lots).",
                        null);
                }
                break;

            case TradeCommandAction.BUY_LIMIT:
            case TradeCommandAction.SELL_LIMIT:
            case TradeCommandAction.BUY_STOP:
            case TradeCommandAction.SELL_STOP:
                if (!req.Volume.HasValue || req.Volume.Value <= 0m || req.Volume.Value > account.MaxLotSize)
                {
                    return new CommandOutcome(false, 400, "INVALID_VOLUME", $"Volume must be between 0 and {account.MaxLotSize}.", null);
                }
                if (!req.Price.HasValue || req.Price.Value <= 0m)
                {
                    return new CommandOutcome(false, 400, "INVALID_PRICE", "Entry price is required for pending orders.", null);
                }
                if (action is TradeCommandAction.BUY_LIMIT or TradeCommandAction.BUY_STOP)
                {
                    if (req.StopLoss is > 0m && req.StopLoss >= req.Price)
                        return new CommandOutcome(false, 400, "INVALID_SL", "Buy stop-loss must be below entry price.", null);
                    if (req.TakeProfit is > 0m && req.TakeProfit <= req.Price)
                        return new CommandOutcome(false, 400, "INVALID_TP", "Buy take-profit must be above entry price.", null);
                }
                else
                {
                    if (req.StopLoss is > 0m && req.StopLoss <= req.Price)
                        return new CommandOutcome(false, 400, "INVALID_SL", "Sell stop-loss must be above entry price.", null);
                    if (req.TakeProfit is > 0m && req.TakeProfit >= req.Price)
                        return new CommandOutcome(false, 400, "INVALID_TP", "Sell take-profit must be below entry price.", null);
                }
                break;

            case TradeCommandAction.MODIFY_POSITION:
            case TradeCommandAction.CLOSE_POSITION:
            case TradeCommandAction.CANCEL_ORDER:
                if (!req.TargetTicket.HasValue || req.TargetTicket.Value <= 0)
                {
                    return new CommandOutcome(false, 400, "INVALID_TICKET", "targetTicket is required for modify/close/cancel.", null);
                }
                if (action == TradeCommandAction.CLOSE_POSITION && req.Volume.HasValue && req.Volume.Value <= 0m)
                {
                    return new CommandOutcome(false, 400, "INVALID_VOLUME", "Partial close volume must be greater than 0.", null);
                }
                break;
        }

        var ttl = action is TradeCommandAction.MARKET_BUY or TradeCommandAction.MARKET_SELL
            ? MarketOrderTtlSeconds
            : NonMarketOrderTtlSeconds;

        var command = new TradeCommand
        {
            Id = Guid.NewGuid(),
            ClientOrderId = req.ClientOrderId.Trim(),
            Mt5AccountId = accountId,
            UserId = userId,
            Action = action,
            Symbol = string.IsNullOrEmpty(symbol) ? "-" : symbol,
            Volume = req.Volume,
            Price = req.Price,
            StopLoss = req.StopLoss is > 0m ? req.StopLoss : null,
            TakeProfit = req.TakeProfit is > 0m ? req.TakeProfit : null,
            TargetTicket = req.TargetTicket,
            Comment = string.IsNullOrWhiteSpace(req.Comment)
                ? "TradingClub Web"
                : req.Comment.Trim()[..Math.Min(req.Comment.Trim().Length, 120)],
            Status = TradeCommandStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddSeconds(ttl),
        };

        _db.Mt5TradeCommands.Add(command);
        await _db.SaveChangesAsync(ct);

        if (account.AccountType == Mt5AccountType.Real)
        {
            _audit.Record(
                userId,
                "mt5.real_order.queued",
                command.Id.ToString(),
                new Dictionary<string, string?>
                {
                    ["account_id"] = accountId.ToString(),
                    ["action"] = action.ToString(),
                    ["symbol"] = command.Symbol,
                    ["volume"] = command.Volume?.ToString(),
                });
        }

        return new CommandOutcome(true, 202, null, null, command);
    }

    public async Task<int> ExpireOverdueAsync(CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var overdue = await _db.Mt5TradeCommands
            .Where(c =>
                (c.Status == TradeCommandStatus.Pending || c.Status == TradeCommandStatus.Sent)
                && c.ExpiresAtUtc <= now)
            .ToListAsync(ct);

        if (overdue.Count == 0)
        {
            return 0;
        }

        foreach (var cmd in overdue)
        {
            cmd.Status = TradeCommandStatus.Expired;
            cmd.CompletedAtUtc = now;
            cmd.ErrorMessage ??= "Command expired before MT5 confirmed execution.";
        }
        await _db.SaveChangesAsync(ct);
        return overdue.Count;
    }

    /// <summary>
    /// Atomically expires overdue commands and claims eligible Pending commands as Sent
    /// so duplicate polls never execute the same trade twice.
    /// </summary>
    public async Task<IReadOnlyList<PendingCommandWireDto>> ClaimPendingForAccountAsync(
        Guid accountId,
        CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        await ExpireOverdueAsync(ct);

        List<TradeCommand> claimed;
        if (_db.Database.IsNpgsql())
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            claimed = await _db.Mt5TradeCommands
                .FromSql($"""
                    SELECT * FROM mt5_trade_commands
                    WHERE mt5_account_id = {accountId}
                      AND status = 'Pending'
                      AND expires_at_utc > {now}
                    ORDER BY created_at_utc
                    LIMIT 10
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(ct);

            foreach (var cmd in claimed)
            {
                cmd.Status = TradeCommandStatus.Sent;
                cmd.SentAtUtc = now;
            }
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        else if (_db.Database.IsRelational())
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            claimed = await _db.Mt5TradeCommands
                .Where(c =>
                    c.Mt5AccountId == accountId
                    && c.Status == TradeCommandStatus.Pending
                    && c.ExpiresAtUtc > now)
                .OrderBy(c => c.CreatedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            foreach (var cmd in claimed)
            {
                cmd.Status = TradeCommandStatus.Sent;
                cmd.SentAtUtc = now;
            }
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        else
        {
            claimed = await _db.Mt5TradeCommands
                .Where(c =>
                    c.Mt5AccountId == accountId
                    && c.Status == TradeCommandStatus.Pending
                    && c.ExpiresAtUtc > now)
                .OrderBy(c => c.CreatedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            foreach (var cmd in claimed)
            {
                cmd.Status = TradeCommandStatus.Sent;
                cmd.SentAtUtc = now;
            }
            await _db.SaveChangesAsync(ct);
        }

        return claimed
            .Select(c => new PendingCommandWireDto(
                c.Id,
                c.Action.ToString(),
                c.Symbol,
                c.Volume,
                c.Price,
                c.StopLoss,
                c.TakeProfit,
                c.TargetTicket,
                c.Comment))
            .ToList();
    }

    /// <summary>
    /// Idempotently records execution results from MT5, including late-fill reconciliation
    /// when a real execution finishes right after server TTL marked the command Expired.
    /// </summary>
    public async Task<TradeCommand?> RecordResultAsync(
        Guid accountId,
        Guid commandId,
        CommandResultPayload result,
        CancellationToken ct)
    {
        var command = await _db.Mt5TradeCommands
            .FirstOrDefaultAsync(c => c.Id == commandId && c.Mt5AccountId == accountId, ct);
        if (command is null)
        {
            return null;
        }

        // Idempotent: do not overwrite an already finalized Executed/Failed command.
        if (command.Status is TradeCommandStatus.Executed or TradeCommandStatus.Failed)
        {
            return command;
        }

        // Late-fill reconciliation: if MT5 executed after Expiry, record reality honestly.
        if (command.Status == TradeCommandStatus.Expired && !result.Success)
        {
            return command;
        }

        command.Status = result.Success ? TradeCommandStatus.Executed : TradeCommandStatus.Failed;
        command.Mt5Retcode = result.Retcode;
        command.Mt5Ticket = result.Ticket;
        command.ExecutedPrice = result.ExecutedPrice;
        command.ErrorMessage = result.Success
            ? null
            : (string.IsNullOrWhiteSpace(result.ErrorMessage) ? $"MT5 retcode {result.Retcode}" : result.ErrorMessage.Trim()[..Math.Min(result.ErrorMessage.Trim().Length, 400)]);
        command.CompletedAtUtc = _clock.GetUtcNow().UtcDateTime;

        await _db.SaveChangesAsync(ct);
        return command;
    }

    public Task<TradeCommand?> GetForUserAsync(
        string userId,
        Guid accountId,
        Guid commandId,
        CancellationToken ct) =>
        _db.Mt5TradeCommands
            .AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.Id == commandId && c.Mt5AccountId == accountId && c.UserId == userId,
                ct);
}
