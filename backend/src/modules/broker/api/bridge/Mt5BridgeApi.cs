using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Application;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.Broker.Infrastructure;

namespace MyBackend.Modules.Broker.Api.Bridge;

/// <summary>
/// Machine-only MT5 Expert Advisor bridge endpoints authenticated strictly via Bearer tc_mt5_* API key.
/// Never accepts browser User JWTs and always reads Authorization via SensitiveHeaders.
/// </summary>
public static class Mt5BridgeApi
{
    public const string RateLimitPolicyName = "mt5-bridge";

    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/mt5")
            .WithTags("MT5 Bridge (machine)")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicyName);

        group.MapPost("/sync", async (
            HttpContext http,
            Mt5SyncPayload payload,
            AppDbContext db,
            Mt5SyncService syncService,
            CancellationToken ct) =>
        {
            var account = await AuthenticateAsync(http, db, ct);
            if (account is null)
            {
                return Results.Json(new { error_code = "INVALID_API_KEY", message = "Invalid or revoked API key." }, statusCode: 401);
            }

            var response = await syncService.SyncAsync(account, payload, ct);
            return Results.Ok(response);
        });

        group.MapGet("/commands/pending", async (
            HttpContext http,
            AppDbContext db,
            TradeCommandService commands,
            CancellationToken ct) =>
        {
            var account = await AuthenticateAsync(http, db, ct);
            if (account is null)
            {
                return Results.Json(new { error_code = "INVALID_API_KEY", message = "Invalid or revoked API key." }, statusCode: 401);
            }

            var pending = await commands.ClaimPendingForAccountAsync(account.Id, ct);
            return Results.Ok(new { commands = pending });
        });

        group.MapPost("/commands/{commandId:guid}/result", async (
            Guid commandId,
            CommandResultPayload result,
            HttpContext http,
            AppDbContext db,
            TradeCommandService commands,
            CancellationToken ct) =>
        {
            var account = await AuthenticateAsync(http, db, ct);
            if (account is null)
            {
                return Results.Json(new { error_code = "INVALID_API_KEY", message = "Invalid or revoked API key." }, statusCode: 401);
            }

            var updated = await commands.RecordResultAsync(account.Id, commandId, result, ct);
            return updated is null
                ? Results.NotFound(new { error_code = "COMMAND_NOT_FOUND" })
                : Results.Ok(new
                {
                    ok = true,
                    commandId = updated.Id,
                    status = updated.Status.ToString(),
                });
        });

        return app;
    }

    private static async Task<Mt5Account?> AuthenticateAsync(
        HttpContext http,
        AppDbContext db,
        CancellationToken ct)
    {
        var rawKey = Mt5ApiKeyHelper.ExtractBearerKey(http);
        if (rawKey is null)
        {
            return null;
        }

        var hash = Mt5ApiKeyHelper.HashKey(rawKey);
        var account = await db.Mt5Accounts
            .FirstOrDefaultAsync(a => a.ApiKeyHash == hash && a.RevokedAtUtc == null, ct);
        if (account is null)
        {
            return null;
        }

        return Mt5ApiKeyHelper.FixedTimeHashEquals(account.ApiKeyHash, hash) ? account : null;
    }
}
