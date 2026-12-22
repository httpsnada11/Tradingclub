using Microsoft.EntityFrameworkCore;
using MyBackend.Models;

namespace MyBackend.Modules.Events.Infrastructure;

public static class EventsModelBuilderExtensions
{
    public static ModelBuilder ApplyEventsStorage(this ModelBuilder modelBuilder)
    {
        var events = modelBuilder.Entity<EventRecord>();
        events.ToTable("events");
        events.HasKey(e => e.Id);
        events.Property(e => e.Id).HasColumnName("id");
        events.Property(e => e.Slug).HasColumnName("slug").HasMaxLength(200).IsRequired();
        events.Property(e => e.Title).HasColumnName("title").HasMaxLength(300).IsRequired();
        events.Property(e => e.Description).HasColumnName("description");
        events.Property(e => e.EventType).HasColumnName("event_type").HasMaxLength(32).IsRequired();
        events.Property(e => e.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        events.Property(e => e.DeliveryMode).HasColumnName("delivery_mode").HasMaxLength(32).IsRequired();
        events.Property(e => e.StartsAtUtc).HasColumnName("starts_at_utc");
        events.Property(e => e.EndsAtUtc).HasColumnName("ends_at_utc");
        events.Property(e => e.Timezone).HasColumnName("timezone").HasMaxLength(100).IsRequired();
        events.Property(e => e.Location).HasColumnName("location").HasMaxLength(500);
        events.Property(e => e.MeetingUrl).HasColumnName("meeting_url").HasMaxLength(1000);
        events.Property(e => e.CapacityNullable).HasColumnName("capacity_nullable");
        events.Property(e => e.RecordingEnabled).HasColumnName("recording_enabled").HasDefaultValue(false);
        events.Property(e => e.ZoomMeetingId).HasColumnName("zoom_meeting_id").HasMaxLength(120);
        events.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        events.Property(e => e.CreatedAtUtc).HasColumnName("created_at_utc");
        events.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at_utc");
        events.HasIndex(e => e.Slug).IsUnique();
        events.HasIndex(e => new { e.StartsAtUtc, e.Status });
        events.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        var sessions = modelBuilder.Entity<EventSessionRecord>();
        sessions.ToTable("event_sessions");
        sessions.HasKey(s => s.Id);
        sessions.Property(s => s.Id).HasColumnName("id");
        sessions.Property(s => s.EventId).HasColumnName("event_id");
        sessions.Property(s => s.Title).HasColumnName("title").HasMaxLength(300).IsRequired();
        sessions.Property(s => s.StartsAtUtc).HasColumnName("starts_at_utc");
        sessions.Property(s => s.EndsAtUtc).HasColumnName("ends_at_utc");
        sessions.Property(s => s.HostName).HasColumnName("host_name_nullable").HasMaxLength(200);
        sessions.Property(s => s.JoinUrl).HasColumnName("join_url_nullable").HasMaxLength(1000);
        sessions.Property(s => s.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        sessions.HasIndex(s => new { s.EventId, s.StartsAtUtc });
        sessions.HasIndex(s => new { s.Id, s.EventId }).IsUnique();
        sessions.HasOne(s => s.Event)
            .WithMany(e => e.Sessions)
            .HasForeignKey(s => s.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        var zoomMeetings = modelBuilder.Entity<EventSessionZoomMeetingRecord>();
        zoomMeetings.ToTable("event_session_zoom_meetings", table =>
        {
            table.HasCheckConstraint(
                "CK_esz_meeting_id_not_empty",
                "\"zoom_meeting_id\" IS NULL OR \"zoom_meeting_id\" <> ''");
            table.HasCheckConstraint(
                "CK_esz_meeting_uuid_not_empty",
                "\"zoom_meeting_uuid\" IS NULL OR \"zoom_meeting_uuid\" <> ''");
        });
        zoomMeetings.HasKey(z => z.EventSessionId);
        zoomMeetings.Property(z => z.EventSessionId).HasColumnName("event_session_id");
        zoomMeetings.Property(z => z.ZoomMeetingId).HasColumnName("zoom_meeting_id").HasMaxLength(120);
        zoomMeetings.Property(z => z.ZoomMeetingUuid).HasColumnName("zoom_meeting_uuid").HasMaxLength(191);
        zoomMeetings.Property(z => z.SyncStatus).HasColumnName("sync_status").HasMaxLength(32).IsRequired().HasDefaultValue("not_synced");
        zoomMeetings.Property(z => z.LastSyncedAtUtc).HasColumnName("last_synced_at_utc");
        zoomMeetings.Property(z => z.LastSyncErrorCode).HasColumnName("last_sync_error_code").HasMaxLength(64);
        zoomMeetings.Property(z => z.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        zoomMeetings.Property(z => z.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        zoomMeetings.HasIndex(z => z.ZoomMeetingId)
            .IsUnique()
            .HasFilter("\"zoom_meeting_id\" IS NOT NULL AND \"zoom_meeting_id\" <> ''");
        zoomMeetings.HasIndex(z => z.ZoomMeetingUuid)
            .IsUnique()
            .HasFilter("\"zoom_meeting_uuid\" IS NOT NULL AND \"zoom_meeting_uuid\" <> ''");
        zoomMeetings.HasOne(z => z.EventSession)
            .WithOne(s => s.ZoomMeeting)
            .HasForeignKey<EventSessionZoomMeetingRecord>(z => z.EventSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        var registrations = modelBuilder.Entity<EventRegistrationRecord>();
        registrations.ToTable("event_registrations");
        registrations.HasKey(r => r.Id);
        registrations.Property(r => r.Id).HasColumnName("id");
        registrations.Property(r => r.EventId).HasColumnName("event_id");
        registrations.Property(r => r.EventSessionId).HasColumnName("event_session_id");
        registrations.Property(r => r.UserId).HasColumnName("user_id").IsRequired();
        registrations.Property(r => r.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        registrations.Property(r => r.AttendanceStatus).HasColumnName("attendance_status").HasMaxLength(32).HasDefaultValue("pending").IsRequired();
        registrations.Property(r => r.RecordingConsentAtUtc).HasColumnName("recording_consent_at_utc");
        registrations.Property(r => r.Source).HasColumnName("source").HasMaxLength(32).HasDefaultValue("web").IsRequired();
        registrations.Property(r => r.RegisteredAtUtc).HasColumnName("registered_at_utc");
        registrations.Property(r => r.CancelledAtUtc).HasColumnName("cancelled_at_utc");
        registrations.HasIndex(r => new { r.EventId, r.UserId }).IsUnique();
        registrations.HasIndex(r => r.UserId);
        registrations.HasOne(r => r.Event)
            .WithMany(e => e.Registrations)
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Cascade);
        registrations.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        registrations.HasOne(r => r.EventSession)
            .WithMany()
            .HasForeignKey(r => new { r.EventSessionId, r.EventId })
            .HasPrincipalKey(s => new { s.Id, s.EventId })
            .OnDelete(DeleteBehavior.Restrict);

        return modelBuilder;
    }
}
