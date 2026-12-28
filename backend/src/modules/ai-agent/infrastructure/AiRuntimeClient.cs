using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MyBackend.Modules.AiAgent.Infrastructure;

public sealed record AiTaskDispatchRequest(
    string TaskId,
    string TenantId,
    string UserId,
    string EntitlementTier,
    string CorrelationId,
    string Workflow,
    JsonElement ContextRef);

public sealed record AiRuntimeHealthResult(bool IsReady, int StatusCode, string Body);

public sealed class AiRuntimeClient
{
    private readonly HttpClient _http;
    private readonly AiAgentOptions _options;

    public AiRuntimeClient(HttpClient http, IOptions<AiAgentOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<AiRuntimeHealthResult> CheckReadyAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("/internal/v1/health/ready", ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            return new AiRuntimeHealthResult(response.IsSuccessStatusCode, (int)response.StatusCode, body);
        }
        catch (Exception ex)
        {
            return new AiRuntimeHealthResult(false, 503, JsonSerializer.Serialize(new { error = ex.Message }));
        }
    }

    public async Task<(int StatusCode, string Body)> DispatchTaskAsync(
        AiTaskDispatchRequest req,
        CancellationToken ct = default)
    {
        var token = ServiceJwtHelper.MintHs256Token(
            _options.ServiceJwtSecret,
            _options.Issuer,
            _options.Audience,
            req.UserId,
            req.TenantId,
            req.EntitlementTier);

        var envelope = new
        {
            event_id = $"evt-{req.TaskId}",
            event_type = "ai.task.requested",
            schema_version = "2.0.0",
            occurred_at = DateTime.UtcNow,
            producer = _options.Issuer,
            tenant_id = req.TenantId,
            user_id = req.UserId,
            correlation_id = req.CorrelationId,
            payload = new
            {
                task_id = req.TaskId,
                idempotency_key = $"idem-{req.TaskId}",
                workflow = req.Workflow,
                entitlement_tier = req.EntitlementTier,
                context_ref = req.ContextRef
            }
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, "/internal/v1/tasks")
        {
            Content = JsonContent.Create(envelope)
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        message.Headers.Add("X-Tenant-Id", req.TenantId);
        message.Headers.Add("X-User-Id", req.UserId);
        message.Headers.Add("X-Entitlements", req.EntitlementTier);
        message.Headers.Add("X-Correlation-Id", req.CorrelationId);

        using var response = await _http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return ((int)response.StatusCode, body);
    }

    public async Task<(int StatusCode, string Body)> GetAdminMetricsSummaryAsync(
        string adminUserId,
        CancellationToken ct = default)
    {
        var token = ServiceJwtHelper.MintHs256Token(
            _options.ServiceJwtSecret,
            _options.Issuer,
            _options.Audience,
            adminUserId,
            _options.DefaultTenantId,
            "vip");

        using var message = new HttpRequestMessage(HttpMethod.Get, "/internal/v1/admin/metrics-summary");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return ((int)response.StatusCode, body);
    }

    public async Task<(int StatusCode, string Body)> SetKillSwitchAsync(
        bool enabled,
        string adminUserId,
        CancellationToken ct = default)
    {
        var token = ServiceJwtHelper.MintHs256Token(
            _options.ServiceJwtSecret,
            _options.Issuer,
            _options.Audience,
            adminUserId,
            _options.DefaultTenantId,
            "vip");

        using var message = new HttpRequestMessage(HttpMethod.Post, "/internal/v1/admin/kill-switch")
        {
            Content = JsonContent.Create(new { enabled })
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return ((int)response.StatusCode, body);
    }
}
