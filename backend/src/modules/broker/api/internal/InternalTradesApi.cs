using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Modules.Broker.Application;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Broker.Api.Internal;

/// <summary>
/// Scoped internal closed-trades endpoint consumed by xmarkets-ai (Python).
/// Returns NormalizedTrade[] matching packages/ai-core/src/ai_core/quant/journal_metrics.py verbatim.
/// </summary>
public static class InternalTradesApi
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/internal/v1/users/{userId}/accounts/{accountId}/trades", async (
            string userId,
            string accountId,
            DateTimeOffset? period_start,
            DateTimeOffset? period_end,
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
            var endUtc = period_end?.UtcDateTime ?? now;
            var startUtc = period_start?.UtcDateTime ?? endUtc.AddDays(-90);

            var deals = await db.Mt5TradeDeals
                .AsNoTracking()
                .Where(d =>
                    d.Mt5AccountId == parsedAccountId
                    && d.DealTimeUtc >= startUtc
                    && d.DealTimeUtc <= endUtc)
                .OrderBy(d => d.DealTimeUtc)
                .ToListAsync(ct);

            var paired = TradePairingService.PairClosedTrades(deals);
            var trades = paired.Select(t => new
            {
                trade_id = t.TradeId,
                symbol = t.Symbol,
                direction = t.Direction,
                opened_at_utc = t.OpenedAtUtc,
                closed_at_utc = t.ClosedAtUtc,
                lot_size = t.LotSize.ToString("0.0000"),
                net_pnl = t.NetPnl.ToString("0.00"),
                planned_risk_amount = t.PlannedRiskAmount?.ToString("0.00"),
                r_multiple = t.RMultiple,
                had_stop_loss = t.HadStopLoss,
            }).ToList();

            var connStatus = Mt5AccountStatusCalculator.Compute(account.LastHeartbeatAtUtc, now);
            return Results.Ok(new
            {
                trades,
                provenance = new
                {
                    source_system = $"tradingclub-mt5:{account.AccountLogin?.ToString() ?? account.Id.ToString("N")[..8]}",
                    calculation_version = "2.0.0",
                    data_as_of_utc = account.LastHeartbeatAtUtc ?? now,
                    is_stale = connStatus != Domain.Mt5ConnectionStatus.Running,
                    sample_size = trades.Count,
                }
            });
        })
        .WithTags("InternalAI")
        .AllowAnonymous();

        return app;
    }
}
