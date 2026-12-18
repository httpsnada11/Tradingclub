namespace MyBackend.Modules.Events.Domain;

public sealed record EventSession(
    Guid Id,
    Guid EventId,
    string Title,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string? HostName,
    string? JoinUrl,
    int SortOrder);

public sealed record EventRecordModel(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    EventType EventType,
    EventStatus Status,
    EventDeliveryMode DeliveryMode,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Timezone,
    string? Location,
    string? MeetingUrl,
    int? CapacityNullable,
    bool RecordingEnabled,
    string? ZoomMeetingId,
    string CreatedByUserId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record EventDetails(
    EventRecordModel Event,
    IReadOnlyList<EventSession> Sessions);

public sealed record EventRegistrationModel(
    Guid Id,
    Guid EventId,
    Guid? EventSessionId,
    string UserId,
    EventRegistrationStatus Status,
    EventAttendanceStatus AttendanceStatus,
    DateTimeOffset? RecordingConsentAtUtc,
    string Source,
    DateTimeOffset RegisteredAtUtc,
    DateTimeOffset? CancelledAtUtc);

public sealed record EventRegistrationSummary(
    Guid EventId,
    int RegisteredCount,
    int? AvailableSeats,
    EventRegistrationModel? CurrentUserRegistration);

public sealed record EventListItem(
    EventRecordModel Event,
    int RegisteredCount,
    int? AvailableSeats,
    EventRegistrationModel? CurrentUserRegistration);

public sealed record AdminEventListItem(
    EventRecordModel Event,
    int RegisteredCount,
    int? AvailableSeats);

public sealed record EventRegistrant(
    EventRegistrationModel Registration,
    string UserFullName,
    string UserEmail);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record EventCreateCommand(
    string Slug,
    string Title,
    string? Description,
    EventType EventType,
    EventStatus Status,
    EventDeliveryMode DeliveryMode,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Timezone,
    string? Location,
    string? MeetingUrl,
    int? CapacityNullable,
    bool RecordingEnabled,
    string? ZoomMeetingId,
    string CreatedByUserId,
    DateTimeOffset NowUtc);

public sealed record EventUpdateCommand(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    EventType EventType,
    EventDeliveryMode DeliveryMode,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Timezone,
    string? Location,
    string? MeetingUrl,
    int? CapacityNullable,
    bool RecordingEnabled,
    string? ZoomMeetingId,
    DateTimeOffset NowUtc);

public sealed record EventSessionCommand(
    Guid EventId,
    Guid? SessionId,
    string Title,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string? HostName,
    string? JoinUrl,
    int SortOrder);

public sealed record RegistrationCreateCommand(
    Guid EventId,
    Guid? EventSessionId,
    string UserId,
    bool RecordingConsent,
    DateTimeOffset NowUtc,
    string Source);

public sealed record RegistrationCancelCommand(
    Guid EventId,
    string UserId,
    DateTimeOffset NowUtc);

public sealed record EventCancelCommand(
    Guid EventId,
    DateTimeOffset NowUtc);
