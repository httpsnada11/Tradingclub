using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.AiAgent.Domain;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Modules.Broker.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Broker.Api.Customer;

public sealed record CreatePairingKeyRequest(string? Nickname);

public sealed record UpdateMt5AccountRequest(
    string? Nickname,
    decimal? MaxLotSize,
    bool RotateKey = false);

public sealed record AnalyzeAccountRequest(int? PeriodDays = null);

public sealed record OrderDraftInput(
    string? Action,
    string? Symbol,
    decimal? Volume,
    decimal? Price,
    decimal? StopLoss,
    decimal? TakeProfit);

public sealed record TradeCopilotRequest(
    string Mode,
    string? Symbol = null,
    string? Prompt = null,
    OrderDraftInput? OrderDraft = null,
    decimal? RiskPct = null);

public sealed class CustomerMt5Api
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts/mt5")
            .WithTags("MT5 Accounts (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapPost("/pairing-key", async (
            CreatePairingKeyRequest? req,
            HttpRequest httpReq,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var baseUrl = $"{httpReq.Scheme}://{httpReq.Host}";
            var result = await service.CreatePairingSlotAsync(
                currentUser.UserId,
                req?.Nickname,
                baseUrl,
                ct);
            return Results.Created($"/api/accounts/mt5/{result.Account.Id}", result);
        });

        group.MapGet("", async (
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var accounts = await service.ListForUserAsync(currentUser.UserId, ct);
            return Results.Ok(new { accounts });
        });

        group.MapPost("/{id:guid}/activate", async (
            Guid id,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var updated = await service.ActivateAsync(currentUser.UserId, id, ct);
            return updated is null
                ? Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." })
                : Results.Ok(updated);
        });

        group.MapPatch("/{id:guid}", async (
            Guid id,
            UpdateMt5AccountRequest req,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var (updated, newKey) = await service.UpdateAsync(
                currentUser.UserId,
                id,
                req.Nickname,
                req.MaxLotSize,
                req.RotateKey,
                ct);
            if (updated is null)
            {
                return Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." });
            }
            return Results.Ok(new { account = updated, apiKey = newKey });
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var removed = await service.DisconnectAsync(currentUser.UserId, id, ct);
            return removed
                ? Results.Ok(new { disconnected = true, accountId = id })
                : Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." });
        });

        group.MapGet("/{id:guid}/overview", async (
            Guid id,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var overview = await service.GetOverviewAsync(currentUser.UserId, id, ct);
            return overview is null
                ? Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." })
                : Results.Ok(overview);
        });

        group.MapPost("/{id:guid}/orders", async (
            Guid id,
            PlaceOrderRequest req,
            ICurrentUser currentUser,
            TradeCommandService commands,
            CancellationToken ct) =>
        {
            var outcome = await commands.CreateCommandAsync(currentUser.UserId, id, req, ct);
            if (!outcome.Ok || outcome.Command is null)
            {
                return Results.Json(
                    new { error_code = outcome.ErrorCode, message = outcome.Message },
                    statusCode: outcome.StatusCode);
            }
            return Results.Json(TradeCommandDto.FromEntity(outcome.Command), statusCode: outcome.StatusCode);
        });

        group.MapGet("/{id:guid}/orders/{commandId:guid}", async (
            Guid id,
            Guid commandId,
            ICurrentUser currentUser,
            TradeCommandService commands,
            CancellationToken ct) =>
        {
            var cmd = await commands.GetForUserAsync(currentUser.UserId, id, commandId, ct);
            return cmd is null
                ? Results.NotFound(new { error_code = "COMMAND_NOT_FOUND", message = "Trade command not found." })
                : Results.Ok(TradeCommandDto.FromEntity(cmd));
        });

        group.MapGet("/{id:guid}/bars", async (
            Guid id,
            string? symbol,
            string? timeframe,
            int? limit,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var bars = await service.GetBarsAsync(
                currentUser.UserId,
                id,
                symbol ?? "EURUSD",
                timeframe ?? "H1",
                limit ?? 120,
                ct);
            return bars is null
                ? Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." })
                : Results.Ok(new
                {
                    symbol = (symbol ?? "EURUSD").Trim().ToUpperInvariant(),
                    timeframe = (timeframe ?? "H1").Trim().ToUpperInvariant(),
                    bars,
                });
        });

        group.MapGet("/{id:guid}/risk-check", async (
            Guid id,
            decimal? volume,
            ICurrentUser currentUser,
            Mt5AccountService service,
            CancellationToken ct) =>
        {
            var risk = await service.GetRiskCheckAsync(currentUser.UserId, id, volume, ct);
            return risk is null
                ? Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." })
                : Results.Ok(risk);
        });

        group.MapPost("/{id:guid}/analyze", async (
            Guid id,
            AnalyzeAccountRequest? req,
            ICurrentUser currentUser,
            IOptions<AiAgentOptions> aiOpts,
            AppDbContext db,
            AiRuntimeClient aiClient,
            CancellationToken ct) =>
        {
            var ownsAccount = await db.Mt5Accounts
                .AsNoTracking()
                .AnyAsync(a => a.Id == id && a.UserId == currentUser.UserId && a.RevokedAtUtc == null, ct);
            if (!ownsAccount)
            {
                return Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." });
            }

            var lookbackDays = Math.Clamp(req?.PeriodDays ?? 180, 7, 365);
            var periodEnd = DateTime.UtcNow;
            var periodStart = periodEnd.AddDays(-lookbackDays);

            var dominantSymbol = await db.Mt5TradeDeals
                .AsNoTracking()
                .Where(d => d.Mt5AccountId == id && d.DealTimeUtc >= periodStart && d.Symbol != "")
                .GroupBy(d => d.Symbol)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefaultAsync(ct) ?? "XAUUSD";

            var taskId = $"task-{Guid.NewGuid():N}";
            var correlationId = $"corr-{Guid.NewGuid():N}";
            var contextRef = JsonSerializer.SerializeToElement(new
            {
                account_id = id.ToString(),
                symbol = dominantSymbol,
                period_start = periodStart.ToString("O"),
                period_end = periodEnd.ToString("O"),
            });

            var record = new AiTaskRecord
            {
                TaskId = taskId,
                TenantId = aiOpts.Value.DefaultTenantId,
                UserId = currentUser.UserId,
                Workflow = "trading_journal_coach",
                CorrelationId = correlationId,
                Status = "running",
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.AiTasks.Add(record);
            await db.SaveChangesAsync(ct);

            var (statusCode, body) = await aiClient.DispatchTaskAsync(
                new AiTaskDispatchRequest(
                    taskId,
                    aiOpts.Value.DefaultTenantId,
                    currentUser.UserId,
                    "pro",
                    correlationId,
                    "trading_journal_coach",
                    contextRef),
                ct);

            if (statusCode is >= 200 and < 300)
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    record.Status = root.TryGetProperty("status", out var s) ? s.GetString() ?? "completed" : "completed";
                    record.ModelVersion = root.TryGetProperty("model_version", out var mv) ? mv.GetString() : null;
                    record.CacheHit = root.TryGetProperty("cache_hit", out var ch) && ch.GetBoolean();
                    record.TotalTokens = root.TryGetProperty("total_tokens", out var tt) ? tt.GetInt32() : 0;
                    record.EstimatedCostUsd = root.TryGetProperty("estimated_cost_usd", out var cost)
                        && decimal.TryParse(cost.ToString(), out var parsedCost) ? parsedCost : 0m;
                    record.ErrorCode = root.TryGetProperty("error_code", out var ec) ? ec.GetString() : null;
                    record.ResultJson = root.TryGetProperty("output_payload", out var op) ? op.GetRawText() : null;
                    record.CompletedAtUtc = DateTime.UtcNow;
                }
                catch
                {
                    record.Status = "failed";
                    record.ErrorCode = "INVALID_AI_RESPONSE";
                }
            }
            else
            {
                record.Status = "failed";
                record.ErrorCode = $"AI_HTTP_{statusCode}";
            }

            await db.SaveChangesAsync(ct);
            return Results.Content(body, "application/json", statusCode: statusCode);
        });

        group.MapPost("/{id:guid}/copilot", async (
            Guid id,
            TradeCopilotRequest req,
            ICurrentUser currentUser,
            IOptions<AiAgentOptions> aiOpts,
            AppDbContext db,
            AiRuntimeClient aiClient,
            CancellationToken ct) =>
        {
            var allowedModes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "chart_analysis",
                "pre_trade_check",
                "position_review",
                "chat",
            };
            var mode = (req.Mode ?? string.Empty).Trim().ToLowerInvariant();
            if (!allowedModes.Contains(mode))
            {
                return Results.BadRequest(new
                {
                    error_code = "INVALID_COPILOT_MODE",
                    message = "mode must be one of: chart_analysis, pre_trade_check, position_review, chat.",
                });
            }

            var ownsAccount = await db.Mt5Accounts
                .AsNoTracking()
                .AnyAsync(a => a.Id == id && a.UserId == currentUser.UserId && a.RevokedAtUtc == null, ct);
            if (!ownsAccount)
            {
                return Results.NotFound(new { error_code = "ACCOUNT_NOT_FOUND", message = "MT5 account not found." });
            }

            var symbol = string.IsNullOrWhiteSpace(req.Symbol)
                ? (req.OrderDraft?.Symbol?.Trim().ToUpperInvariant() ?? "EURUSD")
                : req.Symbol.Trim().ToUpperInvariant();
            var riskPct = Math.Clamp(req.RiskPct ?? 1.0m, 0.1m, 5.0m);
            var periodEnd = DateTime.UtcNow;
            var periodStart = periodEnd.AddDays(-90);
            var taskId = $"task-{Guid.NewGuid():N}";
            var correlationId = $"corr-{Guid.NewGuid():N}";

            var contextRef = JsonSerializer.SerializeToElement(new
            {
                account_id = id.ToString(),
                mode,
                symbol,
                timeframe = "H1",
                risk_pct = riskPct,
                user_prompt = string.IsNullOrWhiteSpace(req.Prompt) ? null : req.Prompt.Trim()[..Math.Min(req.Prompt.Trim().Length, 500)],
                order_draft = req.OrderDraft is null
                    ? null
                    : new
                    {
                        action = req.OrderDraft.Action?.Trim().ToUpperInvariant(),
                        symbol = req.OrderDraft.Symbol?.Trim().ToUpperInvariant() ?? symbol,
                        volume = req.OrderDraft.Volume,
                        price = req.OrderDraft.Price,
                        stop_loss = req.OrderDraft.StopLoss,
                        take_profit = req.OrderDraft.TakeProfit,
                    },
                period_start = periodStart.ToString("O"),
                period_end = periodEnd.ToString("O"),
            });

            var record = new AiTaskRecord
            {
                TaskId = taskId,
                TenantId = aiOpts.Value.DefaultTenantId,
                UserId = currentUser.UserId,
                Workflow = "trade_copilot",
                CorrelationId = correlationId,
                Status = "running",
                CreatedAtUtc = DateTime.UtcNow,
            };
            db.AiTasks.Add(record);
            await db.SaveChangesAsync(ct);

            var (statusCode, body) = await aiClient.DispatchTaskAsync(
                new AiTaskDispatchRequest(
                    taskId,
                    aiOpts.Value.DefaultTenantId,
                    currentUser.UserId,
                    "pro",
                    correlationId,
                    "trade_copilot",
                    contextRef),
                ct);

            if (statusCode is >= 200 and < 300)
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    record.Status = root.TryGetProperty("status", out var s) ? s.GetString() ?? "completed" : "completed";
                    record.ModelVersion = root.TryGetProperty("model_version", out var mv) ? mv.GetString() : null;
                    record.CacheHit = root.TryGetProperty("cache_hit", out var ch) && ch.GetBoolean();
                    record.TotalTokens = root.TryGetProperty("total_tokens", out var tt) ? tt.GetInt32() : 0;
                    record.EstimatedCostUsd = root.TryGetProperty("estimated_cost_usd", out var cost)
                        && decimal.TryParse(cost.ToString(), out var parsedCost) ? parsedCost : 0m;
                    record.ErrorCode = root.TryGetProperty("error_code", out var ec) ? ec.GetString() : null;
                    record.ResultJson = root.TryGetProperty("output_payload", out var op) ? op.GetRawText() : null;
                    record.CompletedAtUtc = DateTime.UtcNow;
                }
                catch
                {
                    record.Status = "failed";
                    record.ErrorCode = "INVALID_AI_RESPONSE";
                }
            }
            else
            {
                record.Status = "failed";
                record.ErrorCode = $"AI_HTTP_{statusCode}";
            }

            await db.SaveChangesAsync(ct);
            return Results.Content(body, "application/json", statusCode: statusCode);
        });

        group.MapGet("/bridge/download", (IWebHostEnvironment env) =>
        {
            var candidates = new[]
            {
                Path.Combine(env.ContentRootPath, "..", "tools", "mt5-bridge", "TradingClubBridge.ex5"),
                Path.Combine(env.ContentRootPath, "wwwroot", "downloads", "TradingClubBridge.ex5"),
            };
            var found = candidates.Select(Path.GetFullPath).FirstOrDefault(File.Exists);
            if (found is null)
            {
                return Results.NotFound(new
                {
                    error_code = "BRIDGE_BINARY_NOT_FOUND",
                    message = "TradingClubBridge.ex5 has not been compiled yet. Compile tools/mt5-bridge/TradingClubBridge.mq5 in MetaEditor (F7).",
                });
            }

            return Results.File(
                found,
                contentType: "application/octet-stream",
                fileDownloadName: "TradingClubBridge.ex5");
        });

        return app;
    }
}
