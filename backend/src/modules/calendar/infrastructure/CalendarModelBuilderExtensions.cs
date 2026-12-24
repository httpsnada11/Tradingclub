using Microsoft.EntityFrameworkCore;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Infrastructure;

/// <summary>
/// Calendar-owned EF mapping. AppDbContext calls this from OnModelCreating so the
/// module keeps its schema without leaking entity references into application code.
/// </summary>
public static class CalendarModelBuilderExtensions
{
    public static ModelBuilder ApplyCalendarStorage(this ModelBuilder modelBuilder)
    {
        var events = modelBuilder.Entity<CalendarEventRecord>();
        events.ToTable("calendar_events");
        events.HasKey(value => new { value.SourceEventId, value.SourceValueId });
        events.Property(value => value.SourceEventId).HasColumnName("source_event_id");
        events.Property(value => value.SourceValueId).HasColumnName("source_value_id");
        events.Property(value => value.StartsAtUtc).HasColumnName("starts_at_utc");
        events.Property(value => value.Country).HasColumnName("country").HasMaxLength(120);
        events.Property(value => value.Currency).HasColumnName("currency").HasMaxLength(8);
        events.Property(value => value.TitleEn).HasColumnName("title_en").HasMaxLength(300);
        events.Property(value => value.TitleEs).HasColumnName("title_es").HasMaxLength(300);
        events.Property(value => value.Impact).HasColumnName("impact").HasConversion<string>().HasMaxLength(16);
        events.Property(value => value.Unit).HasColumnName("unit").HasMaxLength(40);
        events.Property(value => value.Multiplier).HasColumnName("multiplier");
        events.Property(value => value.Digits).HasColumnName("digits");
        events.Property(value => value.Forecast).HasColumnName("forecast").HasPrecision(28, 10);
        events.Property(value => value.Previous).HasColumnName("previous").HasPrecision(28, 10);
        events.Property(value => value.Actual).HasColumnName("actual").HasPrecision(28, 10);
        events.Property(value => value.RevisedPrevious).HasColumnName("revised_previous").HasPrecision(28, 10);
        events.Property(value => value.LastChangeId).HasColumnName("last_change_id");
        events.Property(value => value.UpdatedAtUtc).HasColumnName("updated_at_utc");
        events.Property(value => value.ActualOutcome)
            .HasColumnName("actual_outcome")
            .HasConversion<string>()
            .HasMaxLength(16)
            .HasDefaultValue(CalendarActualOutcome.None);
        events.Property(value => value.Period).HasColumnName("period").HasMaxLength(40);
        events.HasIndex(value => value.StartsAtUtc);
        events.HasIndex(value => value.Currency);

        var state = modelBuilder.Entity<CalendarIngestStateRecord>();
        state.ToTable("calendar_ingest_state");
        state.HasKey(value => value.Id);
        state.Property(value => value.Id).HasColumnName("id").ValueGeneratedNever();
        state.Property(value => value.LastReceivedUtc).HasColumnName("last_received_utc");
        state.Property(value => value.LastChangeId).HasColumnName("last_change_id");
        state.Property(value => value.TerminalConnected).HasColumnName("terminal_connected");
        state.Property(value => value.UpdatedAtUtc).HasColumnName("updated_at_utc");

        return modelBuilder;
    }
}
