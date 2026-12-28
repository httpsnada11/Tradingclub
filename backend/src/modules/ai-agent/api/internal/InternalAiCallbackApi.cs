using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.AiAgent.Domain;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.AiAgent.Api.Internal;

public sealed record AiTaskCallbackDto(
    [property: JsonPropertyName("task_id")] string TaskId,
    [property: JsonPropertyName("tenant_id")] string TenantId,
    [property: JsonPropertyName("user_id")] string UserId,
    [property: JsonPropertyName("correlation_id")] string CorrelationId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("output_payload")] JsonElement? OutputPayload,
    [property: JsonPropertyName("model_version")] string ModelVersion,
    [property: JsonPropertyName("cache_hit")] bool CacheHit,
    [property: JsonPropertyName("total_tokens")] int TotalTokens,
    [property: JsonPropertyName("estimated_cost_usd")] decimal EstimatedCostUsd,
    [property: JsonPropertyName("error_code")] string? ErrorCode);

public static class InternalAiCallbackApi
{
    public static IEndpointRouteBuilder MapInternalAiCallbackApi(this IEndpointRouteBuilder app)
    {
        app.MapPost("/internal/v1/ai-tasks/{taskId}/result", async (
            string taskId,
            AiTaskCallbackDto dto,
            HttpContext http,
            AppDbContext db,
            IOptions<AiAgentOptions> opts,
            CancellationToken ct) =>
        {
            var authHeader = SensitiveHeaders.Get(http, "Authorization") ?? string.Empty;
            if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            var token = authHeader["Bearer ".Length..].Trim();
            if (!ServiceJwtHelper.TryVerifyHs256Token(token, opts.Value.ServiceJwtSecret, opts.Value.PythonIssuer, out _))
            {
                return Results.Json(new { error_code = "UNAUTHORIZED" }, statusCode: 401);
            }

            var record = await db.AiTasks.FindAsync([taskId], ct);
            if (record is null)
            {
                record = new AiTaskRecord
                {
                    TaskId = taskId,
                    TenantId = dto.TenantId,
                    UserId = dto.UserId,
                    CorrelationId = dto.CorrelationId,
                    Workflow = "callback",
                    CreatedAtUtc = DateTime.UtcNow
                };
                db.AiTasks.Add(record);
            }

            record.Status = dto.Status;
            record.ResultJson = dto.OutputPayload?.GetRawText();
            record.ModelVersion = dto.ModelVersion;
            record.CacheHit = dto.CacheHit;
            record.TotalTokens = dto.TotalTokens;
            record.EstimatedCostUsd = dto.EstimatedCostUsd;
            record.ErrorCode = dto.ErrorCode;
            record.CompletedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Accepted($"/api/ai-agent/tasks/{taskId}", new { accepted = true, task_id = taskId });
        })
        .WithTags("InternalAI")
        .AllowAnonymous();

        return app;
    }
}
