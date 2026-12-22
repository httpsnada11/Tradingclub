namespace MyBackend.Modules.Events.Domain;

public static class EventZoomSyncStatuses
{
    public const string NotSynced = "not_synced";
    public const string Syncing = "syncing";
    public const string Synced = "synced";
    public const string Failed = "failed";
    public const string NotFound = "not_found";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        NotSynced,
        Syncing,
        Synced,
        Failed,
        NotFound
    };

    public static bool IsAllowed(string? status)
        => status is not null && Allowed.Contains(status);
}

public sealed record EventZoomMeetingStatus(
    Guid EventId,
    Guid SessionId,
    string? ZoomMeetingId,
    string? ZoomMeetingUuid,
    string SyncStatus,
    DateTime? LastSyncedAtUtc,
    string? LastSyncErrorCode,
    string? Topic,
    string? StartTime,
    int? Duration,
    string? Timezone,
    string? ZoomStatus)
{
    public bool HasLocalLink =>
        !string.IsNullOrWhiteSpace(ZoomMeetingId) || !string.IsNullOrWhiteSpace(ZoomMeetingUuid);
}

public sealed record EventZoomSessionContext(
    Guid EventId,
    Guid SessionId,
    string EventTitle,
    string? EventDescription,
    string EventStatus,
    string Timezone,
    DateTime EventStartsAtUtc,
    DateTime EventEndsAtUtc,
    string SessionTitle,
    DateTime SessionStartsAtUtc,
    DateTime SessionEndsAtUtc,
    int ActiveRegistrationCount,
    EventZoomMeetingStatus? Meeting);

public sealed record EventZoomMeetingSave(
    string? ZoomMeetingId,
    string? ZoomMeetingUuid,
    string SyncStatus,
    DateTime? LastSyncedAtUtc,
    string? LastSyncErrorCode,
    DateTime UpdatedAtUtc,
    string? Topic,
    string? StartTime,
    int? Duration,
    string? Timezone,
    string? ZoomStatus,
    string? JoinUrl = null,
    bool UpdateJoinUrl = false);
