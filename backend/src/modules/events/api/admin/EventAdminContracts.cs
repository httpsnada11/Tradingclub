namespace MyBackend.Modules.Events.Api.Admin;

public sealed record AdminEventListQuery
{
    public int? Page { get; init; }
    public int? PageSize { get; init; }
    public string? Sort { get; init; }
    public string? Status { get; init; }
    public string? Type { get; init; }
}

public sealed record AdminRegistrationsQuery
{
    public int? Page { get; init; }
    public int? PageSize { get; init; }
    public string? Status { get; init; }
    public string? AttendanceStatus { get; init; }
}

public sealed record CreateEventRequest
{
    public string? Slug { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? EventType { get; init; }
    public string? DeliveryMode { get; init; }
    public DateTimeOffset? StartsAtUtc { get; init; }
    public DateTimeOffset? EndsAtUtc { get; init; }
    public string? Timezone { get; init; }
    public string? Location { get; init; }
    public string? MeetingUrl { get; init; }
    public int? Capacity { get; init; }
    public bool RecordingEnabled { get; init; }
    public string? ZoomMeetingId { get; init; }
}

public sealed record UpdateEventRequest
{
    public string? Slug { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? EventType { get; init; }
    public string? DeliveryMode { get; init; }
    public DateTimeOffset? StartsAtUtc { get; init; }
    public DateTimeOffset? EndsAtUtc { get; init; }
    public string? Timezone { get; init; }
    public string? Location { get; init; }
    public string? MeetingUrl { get; init; }
    public int? Capacity { get; init; }
    public bool RecordingEnabled { get; init; }
    public string? ZoomMeetingId { get; init; }
}

public sealed record UpsertEventSessionRequest
{
    public string? Title { get; init; }
    public DateTimeOffset? StartsAtUtc { get; init; }
    public DateTimeOffset? EndsAtUtc { get; init; }
    public string? HostName { get; init; }
    public string? JoinUrl { get; init; }
    public int? SortOrder { get; init; }
}

public sealed record BulkCreateEventSessionsRequest
{
    public IReadOnlyList<UpsertEventSessionRequest>? Sessions { get; init; }
}

public sealed record UpdateAttendanceRequest
{
    public string? AttendanceStatus { get; init; }
}

public sealed record AdminEventSessionDto(
    Guid Id,
    Guid EventId,
    string Title,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string? HostName,
    string? JoinUrl,
    int SortOrder);

public sealed record AdminEventListItemDto(
    Guid Id,
    string Slug,
    string Title,
    string EventType,
    string Status,
    string DeliveryMode,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Timezone,
    int? Capacity,
    int RegisteredCount,
    int? AvailableSeats,
    bool RecordingEnabled);

public sealed record AdminEventDetailDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string EventType,
    string Status,
    string DeliveryMode,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Timezone,
    string? Location,
    string? MeetingUrl,
    int? Capacity,
    int RegisteredCount,
    int? AvailableSeats,
    bool RecordingEnabled,
    string? ZoomMeetingId,
    string CreatedByUserId,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<AdminEventSessionDto> Sessions);

public sealed record AdminRegistrantDto(
    Guid RegistrationId,
    Guid EventId,
    Guid? EventSessionId,
    string UserId,
    string UserFullName,
    string UserEmail,
    string Status,
    string AttendanceStatus,
    DateTime? RecordingConsentAtUtc,
    DateTime RegisteredAtUtc,
    DateTime? CancelledAtUtc);

public sealed record AdminPagedResponseDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record AdminEventZoomMeetingDto(
    Guid EventId,
    Guid SessionId,
    bool HasLocalLink,
    string? ZoomMeetingId,
    string SyncStatus,
    DateTime? LastSyncedAtUtc,
    string? LastSyncErrorCode,
    string? Topic,
    string? StartTime,
    int? Duration,
    string? Timezone,
    string? ZoomStatus);
