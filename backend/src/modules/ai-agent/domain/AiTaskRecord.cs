namespace MyBackend.Modules.AiAgent.Domain;

public sealed class AiTaskRecord
{
    public string TaskId { get; set; } = string.Empty;
    public string TenantId { get; set; } = "xmarkets-default";
    public string UserId { get; set; } = string.Empty;
    public string Workflow { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public string? ResultJson { get; set; }
    public string? ModelVersion { get; set; }
    public bool CacheHit { get; set; }
    public int TotalTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public string? ErrorCode { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
