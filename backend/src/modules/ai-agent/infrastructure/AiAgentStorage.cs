using Microsoft.EntityFrameworkCore;
using MyBackend.Modules.AiAgent.Domain;

namespace MyBackend.Modules.AiAgent.Infrastructure;

public static class AiAgentStorage
{
    public static void ApplyAiAgentStorage(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AiTaskRecord>(entity =>
        {
            entity.ToTable("ai_tasks");
            entity.HasKey(x => x.TaskId);
            entity.Property(x => x.TaskId).HasColumnName("task_id").HasMaxLength(64);
            entity.Property(x => x.TenantId).HasColumnName("tenant_id").HasMaxLength(64).IsRequired();
            entity.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(64).IsRequired();
            entity.Property(x => x.Workflow).HasColumnName("workflow").HasMaxLength(64).IsRequired();
            entity.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
            entity.Property(x => x.ResultJson).HasColumnName("result_json");
            entity.Property(x => x.ModelVersion).HasColumnName("model_version").HasMaxLength(128);
            entity.Property(x => x.CacheHit).HasColumnName("cache_hit").IsRequired();
            entity.Property(x => x.TotalTokens).HasColumnName("total_tokens").IsRequired();
            entity.Property(x => x.EstimatedCostUsd).HasColumnName("estimated_cost_usd").HasPrecision(12, 6);
            entity.Property(x => x.ErrorCode).HasColumnName("error_code").HasMaxLength(64);
            entity.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            entity.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        });
    }
}
