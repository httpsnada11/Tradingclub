namespace MyBackend.Modules.Events.Api.Customer;

public sealed record EventListQuery
{
    public int? Page { get; init; }
    public int? PageSize { get; init; }
    public string? Sort { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public string? Type { get; init; }
    public bool? Upcoming { get; init; }
}

public sealed record RegisterForEventRequest
{
    public Guid? EventSessionId { get; init; }
    public bool RecordingConsent { get; init; }
}

public sealed record EventSessionDto(
    Guid Id,
    Guid EventId,
    string Title,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string? HostName,
    string? JoinUrl,
    int SortOrder);

public sealed record MyEventRegistrationDto(
    Guid Id,
    Guid EventId,
    Guid? EventSessionId,
    string Status,
    string AttendanceStatus,
    DateTime? RecordingConsentAtUtc,
    DateTime RegisteredAtUtc,
    DateTime? CancelledAtUtc);

public sealed record EventListItemDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string EventType,
    string DeliveryMode,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Timezone,
    string? Location,
    string? MeetingUrl,
    int? Capacity,
    int? AvailableSeats,
    bool RecordingEnabled,
    bool IsRegistered,
    string? MyRegistrationStatus);

public sealed record EventDetailDto(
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
    int? AvailableSeats,
    bool RecordingEnabled,
    string? ZoomMeetingId,
    IReadOnlyList<EventSessionDto> Sessions,
    MyEventRegistrationDto? MyRegistration);

public sealed record EventRegistrationResponseDto(
    Guid Id,
    Guid EventId,
    Guid? EventSessionId,
    string Status,
    string AttendanceStatus,
    DateTime? RecordingConsentAtUtc,
    DateTime RegisteredAtUtc);

public sealed record PagedResponseDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
