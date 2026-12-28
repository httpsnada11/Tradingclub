using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent.Domain;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.AiAgent.Api.Customer;

public sealed record SubmitAiTaskRequest(
    string Workflow,
    JsonElement? ContextRef,
    string? EntitlementTier = "pro");

public static class CustomerAiAgentApi
{
    public static IEndpointRouteBuilder MapCustomerAiAgentApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai-agent")
            .WithTags("AiAgent")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/health", async (AiRuntimeClient client, CancellationToken ct) =>
        {
            var result = await client.CheckReadyAsync(ct);
            return Results.Content(result.Body, "application/json", statusCode: result.StatusCode);
        });

        group.MapPost("/tasks", async (
            SubmitAiTaskRequest req,
            ICurrentUser currentUser,
            IOptions<AiAgentOptions> opts,
            AppDbContext db,
            AiRuntimeClient client,
            CancellationToken ct) =>
        {
            var taskId = $"task-{Guid.NewGuid():N}";
            var correlationId = $"corr-{Guid.NewGuid():N}";
            var contextRef = req.ContextRef ?? JsonSerializer.SerializeToElement(new { });
            var tier = string.IsNullOrWhiteSpace(req.EntitlementTier) ? "pro" : req.EntitlementTier.Trim().ToLowerInvariant();

            var record = new AiTaskRecord
            {
                TaskId = taskId,
                TenantId = opts.Value.DefaultTenantId,
                UserId = currentUser.UserId,
                Workflow = req.Workflow,
                CorrelationId = correlationId,
                Status = "running",
                CreatedAtUtc = DateTime.UtcNow
            };
            db.AiTasks.Add(record);
            await db.SaveChangesAsync(ct);

            var (statusCode, body) = await client.DispatchTaskAsync(
                new AiTaskDispatchRequest(
                    taskId,
                    opts.Value.DefaultTenantId,
                    currentUser.UserId,
                    tier,
                    correlationId,
                    req.Workflow,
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

        group.MapGet("/tasks", async (
            int? take,
            ICurrentUser currentUser,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var limit = Math.Clamp(take ?? 20, 1, 50);
            var tasks = await db.AiTasks
                .AsNoTracking()
                .Where(t => t.UserId == currentUser.UserId)
                .OrderByDescending(t => t.CreatedAtUtc)
                .Take(limit)
                .ToListAsync(ct);
            return Results.Ok(new { tasks });
        });

        group.MapGet("/tasks/{taskId}", async (
            string taskId,
            ICurrentUser currentUser,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var record = await db.AiTasks.FindAsync([taskId], ct);
            if (record is null || record.UserId != currentUser.UserId)
            {
                return Results.NotFound(new { error_code = "TASK_NOT_FOUND" });
            }
            return Results.Ok(record);
        });

        return app;
    }
}
