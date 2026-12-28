using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Broker.Api.Internal;

/// <summary>
/// Read-only scoped live MT5 account snapshot consumed by xmarkets-ai (Python).
/// Zero broker credentials or API keys are ever returned.
/// </summary>
public static class InternalAccountSnapshotApi
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/internal/v1/users/{userId}/accounts/{accountId}/snapshot", async (
            string userId,
            string accountId,
            HttpContext http,
            AppDbContext db,
            IOptions<AiAgentOptions> aiOpts,
            TimeProvider clock,
            CancellationToken ct) =>
        {
            var authHeader = SensitiveHeaders.Get(http, "Authorization") ?? string.Empty;
            if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            var token = authHeader["Bearer ".Length..].Trim();
            if (!ServiceJwtHelper.TryVerifyHs256Token(token, aiOpts.Value.ServiceJwtSecret, aiOpts.Value.PythonIssuer, out _))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            if (!Guid.TryParse(accountId, out var parsedAccountId))
            {
                return Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND" });
            }

            var account = await db.Mt5Accounts
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == parsedAccountId && a.UserId == userId && a.RevokedAtUtc == null, ct);
            if (account is null)
            {
                return Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND" });
            }

            var now = clock.GetUtcNow().UtcDateTime;
            var status = Mt5AccountStatusCalculator.Compute(account.LastHeartbeatAtUtc, now);
            var isStale = status != Domain.Mt5ConnectionStatus.Running;

            var openPositions = await db.Mt5OpenPositions
                .AsNoTracking()
                .Where(p => p.Mt5AccountId == parsedAccountId)
                .OrderByDescending(p => p.OpenedAtUtc)
                .Select(p => new
                {
                    ticket = p.Ticket,
                    symbol = p.Symbol,
                    position_type = p.PositionType,
                    volume = p.Volume.ToString("0.0000"),
                    price_open = p.PriceOpen.ToString("0.######"),
                    stop_loss = p.StopLoss.HasValue ? p.StopLoss.Value.ToString("0.######") : null,
                    take_profit = p.TakeProfit.HasValue ? p.TakeProfit.Value.ToString("0.######") : null,
                    price_current = p.PriceCurrent.ToString("0.######"),
                    swap = p.Swap.ToString("0.00"),
                    profit = p.Profit.ToString("0.00"),
                    opened_at_utc = DateTime.SpecifyKind(p.OpenedAtUtc, DateTimeKind.Utc),
                })
                .ToListAsync(ct);

            var pendingOrders = await db.Mt5PendingOrders
                .AsNoTracking()
                .Where(o => o.Mt5AccountId == parsedAccountId)
                .OrderByDescending(o => o.PlacedAtUtc)
                .Select(o => new
                {
                    ticket = o.Ticket,
                    symbol = o.Symbol,
                    order_type = o.OrderType,
                    volume = o.Volume.ToString("0.0000"),
                    price_open = o.PriceOpen.ToString("0.######"),
                    stop_loss = o.StopLoss.HasValue ? o.StopLoss.Value.ToString("0.######") : null,
                    take_profit = o.TakeProfit.HasValue ? o.TakeProfit.Value.ToString("0.######") : null,
                    placed_at_utc = DateTime.SpecifyKind(o.PlacedAtUtc, DateTimeKind.Utc),
                })
                .ToListAsync(ct);

            var quotes = await db.Mt5SymbolQuotes
                .AsNoTracking()
                .Where(q => q.Mt5AccountId == parsedAccountId)
                .OrderBy(q => q.Symbol)
                .Select(q => new
                {
                    symbol = q.Symbol,
                    bid = q.Bid.ToString("0.######"),
                    ask = q.Ask.ToString("0.######"),
                    spread_points = q.SpreadPoints,
                    digits = q.Digits,
                    updated_at_utc = DateTime.SpecifyKind(q.UpdatedAtUtc, DateTimeKind.Utc),
                })
                .ToListAsync(ct);

            return Results.Ok(new
            {
                account = new
                {
                    account_id = account.Id,
                    login = account.AccountLogin,
                    broker_server = account.BrokerServer,
                    account_type = account.AccountType.ToString(),
                    currency = account.Currency,
                    leverage = account.Leverage,
                    balance = account.Balance.ToString("0.00"),
                    equity = account.Equity.ToString("0.00"),
                    margin = account.Margin.ToString("0.00"),
                    free_margin = account.FreeMargin.ToString("0.00"),
                    floating_profit = account.FloatingProfit.ToString("0.00"),
                    max_lot_size = account.MaxLotSize.ToString("0.0000"),
                    trade_allowed = account.TradeAllowed,
                    status = Mt5AccountStatusCalculator.ToWire(status),
                    last_heartbeat_at_utc = account.LastHeartbeatAtUtc.HasValue
                        ? DateTime.SpecifyKind(account.LastHeartbeatAtUtc.Value, DateTimeKind.Utc)
                        : (DateTime?)null,
                },
                open_positions = openPositions,
                pending_orders = pendingOrders,
                quotes,
                provenance = new
                {
                    source_system = $"tradingclub-mt5:{account.AccountLogin?.ToString() ?? account.Id.ToString("N")[..8]}",
                    calculation_version = "2.0.0",
                    data_as_of_utc = account.LastHeartbeatAtUtc.HasValue
                        ? DateTime.SpecifyKind(account.LastHeartbeatAtUtc.Value, DateTimeKind.Utc)
                        : now,
                    is_stale = isStale,
                    sample_size = openPositions.Count + pendingOrders.Count + quotes.Count,
                },
            });
        })
        .WithTags("InternalAI")
        .AllowAnonymous();

        return app;
    }
}
