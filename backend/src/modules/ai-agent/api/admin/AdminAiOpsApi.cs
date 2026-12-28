using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Shared.Audit;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.AiAgent.Api.Admin;

public sealed record ToggleKillSwitchRequest(bool Enabled);

/// <summary>
/// Real Admin AI Operations API guarded by AdminOnly policy.
/// Zero hardcoded numbers — aggregates strictly from live xmarkets-ai health/metrics
/// and persisted ai_tasks rows.
/// </summary>
public static class AdminAiOpsApi
{
    public static IEndpointRouteBuilder MapAdminAiOpsApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/ai-ops")
            .WithTags("AdminAiOps")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapGet("/overview", async (
            ICurrentUser currentUser,
            AppDbContext db,
            AiRuntimeClient client,
            CancellationToken ct) =>
        {
            var healthTask = client.CheckReadyAsync(ct);
            var runtimeMetricsTask = SafeGetMetricsAsync(client, currentUser.UserId, ct);
            var cutoff = DateTime.UtcNow.AddHours(-24);

            var recentTasks = await db.AiTasks
                .AsNoTracking()
                .Where(t => t.CreatedAtUtc >= cutoff)
                .ToListAsync(ct);

            await Task.WhenAll(healthTask, runtimeMetricsTask);
            var health = await healthTask;
            var runtimeMetrics = await runtimeMetricsTask;

            var totalCount = recentTasks.Count;
            var completedCount = recentTasks.Count(t => t.Status == "completed");
            var failedCount = recentTasks.Count(t => t.Status is "failed" or "degraded_unavailable");
            var cacheHits = recentTasks.Count(t => t.CacheHit);
            var totalTokens = recentTasks.Sum(t => t.TotalTokens);
            var totalCost = recentTasks.Sum(t => t.EstimatedCostUsd);

            var cacheHitRatePct = totalCount > 0
                ? Math.Round((decimal)cacheHits / totalCount * 100m, 1)
                : 0m;
            var successRatePct = totalCount > 0
                ? Math.Round((decimal)completedCount / totalCount * 100m, 1)
                : 0m;

            object? parsedHealth = null;
            try { parsedHealth = JsonSerializer.Deserialize<JsonElement>(health.Body); } catch { }

            return Results.Ok(new
            {
                ai_ready = health.IsReady,
                ai_health_status_code = health.StatusCode,
                ai_health = parsedHealth,
                runtime = runtimeMetrics,
                tradingclub_tasks_24h = new
                {
                    total = totalCount,
                    completed = completedCount,
                    failed = failedCount,
                    cache_hits = cacheHits,
                    cache_hit_rate_pct = cacheHitRatePct,
                    success_rate_pct = successRatePct,
                    total_tokens = totalTokens,
                    estimated_cost_usd = totalCost
                }
            });
        });

        group.MapGet("/tasks", async (
            int? take,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var limit = Math.Clamp(take ?? 30, 1, 100);
            var tasks = await db.AiTasks
                .AsNoTracking()
                .OrderByDescending(t => t.CreatedAtUtc)
                .Take(limit)
                .Select(t => new
                {
                    t.TaskId,
                    t.UserId,
                    t.Workflow,
                    t.Status,
                    t.ModelVersion,
                    t.CacheHit,
                    t.TotalTokens,
                    t.EstimatedCostUsd,
                    t.ErrorCode,
                    t.CreatedAtUtc,
                    t.CompletedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(new { tasks });
        });

        group.MapPost("/kill-switch", async (
            ToggleKillSwitchRequest req,
            ICurrentUser currentUser,
            AiRuntimeClient client,
            IAuditLog audit,
            CancellationToken ct) =>
        {
            var (statusCode, body) = await client.SetKillSwitchAsync(req.Enabled, currentUser.UserId, ct);
            if (statusCode is >= 200 and < 300)
            {
                audit.Record(
                    currentUser.UserId,
                    req.Enabled ? "ai.kill_switch.enabled" : "ai.kill_switch.disabled",
                    "xmarkets:ai:global_kill_switch");
            }
            return Results.Content(body, "application/json", statusCode: statusCode);
        });

        return app;
    }

    private static async Task<JsonElement?> SafeGetMetricsAsync(
        AiRuntimeClient client,
        string adminUserId,
        CancellationToken ct)
    {
        try
        {
            var (code, body) = await client.GetAdminMetricsSummaryAsync(adminUserId, ct);
            if (code is >= 200 and < 300)
            {
                return JsonSerializer.Deserialize<JsonElement>(body);
            }
        }
        catch
        {
            // Runtime offline — caller already surfaces ai_ready = false.
        }
        return null;
    }
}
