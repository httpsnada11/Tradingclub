using Microsoft.EntityFrameworkCore;
using MyBackend.Models;

namespace MyBackend.Modules.FirstSteps.Infrastructure;

public static class FirstStepsModelBuilderExtensions
{
    public static ModelBuilder ApplyFirstStepsStorage(this ModelBuilder modelBuilder)
    {
        var progress = modelBuilder.Entity<FirstStepsProgressRecord>();
        progress.ToTable("first_steps_progress");
        progress.HasKey(p => p.Id);
        progress.Property(p => p.Id).HasColumnName("id");
        progress.Property(p => p.UserId).HasColumnName("user_id").IsRequired();
        progress.Property(p => p.StepId).HasColumnName("step_id").HasMaxLength(64).IsRequired();
        progress.Property(p => p.CompletedAtUtc).HasColumnName("completed_at_utc").IsRequired();
        progress.HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .HasConstraintName("FK_first_steps_progress_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        progress.HasIndex(p => new { p.UserId, p.StepId })
            .IsUnique()
            .HasDatabaseName("ux_first_steps_progress_user_step");

        return modelBuilder;
    }
}
