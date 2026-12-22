namespace MyBackend.Modules.Events.Infrastructure;

public sealed class EventRecord
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string DeliveryMode { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string Timezone { get; set; } = string.Empty;
    public string? Location { get; set; }
    public string? MeetingUrl { get; set; }
    public int? CapacityNullable { get; set; }
    public bool RecordingEnabled { get; set; }
    public string? ZoomMeetingId { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public List<EventSessionRecord> Sessions { get; set; } = [];
    public List<EventRegistrationRecord> Registrations { get; set; } = [];
}

public sealed class EventSessionRecord
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string? HostName { get; set; }
    public string? JoinUrl { get; set; }
    public int SortOrder { get; set; }

    public EventRecord? Event { get; set; }
    public EventSessionZoomMeetingRecord? ZoomMeeting { get; set; }
}

public sealed class EventSessionZoomMeetingRecord
{
    public Guid EventSessionId { get; set; }
    public string? ZoomMeetingId { get; set; }
    public string? ZoomMeetingUuid { get; set; }
    public string SyncStatus { get; set; } = "not_synced";
    public DateTime? LastSyncedAtUtc { get; set; }
    public string? LastSyncErrorCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public EventSessionRecord? EventSession { get; set; }
}

public sealed class EventRegistrationRecord
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid? EventSessionId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string AttendanceStatus { get; set; } = "pending";
    public DateTime? RecordingConsentAtUtc { get; set; }
    public string Source { get; set; } = "web";
    public DateTime RegisteredAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public EventRecord? Event { get; set; }
    public EventSessionRecord? EventSession { get; set; }
}
