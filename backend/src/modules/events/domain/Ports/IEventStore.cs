namespace MyBackend.Modules.Events.Domain.Ports;

public interface IEventStore
{
    Task<PagedResult<EventListItem>> ListPublishedAsync(
        DateTimeOffset nowUtc,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        EventType? type,
        bool upcomingOnly,
        string sort,
        int page,
        int pageSize,
        string? currentUserId,
        CancellationToken cancellationToken);

    Task<EventDetails?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<EventRegistrationModel?> GetRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken);

    Task<int> CountActiveRegistrationsAsync(Guid eventId, CancellationToken cancellationToken);

    Task<EventRegistrationModel> RegisterAsync(RegistrationCreateCommand command, CancellationToken cancellationToken);

    Task<EventRegistrationModel?> CancelRegistrationAsync(RegistrationCancelCommand command, CancellationToken cancellationToken);

    Task<PagedResult<AdminEventListItem>> ListAdminAsync(
        EventStatus? status,
        EventType? type,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<EventDetails?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<EventRecordModel> CreateEventAsync(EventCreateCommand command, CancellationToken cancellationToken);

    Task<EventRecordModel?> UpdateEventAsync(EventUpdateCommand command, CancellationToken cancellationToken);

    Task<EventRecordModel?> PublishEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task<EventRecordModel?> CancelEventAsync(EventCancelCommand command, CancellationToken cancellationToken);

    Task<EventRecordModel?> CompleteEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken);

    Task<EventSession?> AddSessionAsync(EventSessionCommand command, CancellationToken cancellationToken);

    Task<IReadOnlyList<EventSession>?> BulkAddSessionsAsync(
        Guid eventId,
        IReadOnlyList<EventSessionCommand> commands,
        CancellationToken cancellationToken);

    Task<EventSession?> UpdateSessionAsync(EventSessionCommand command, CancellationToken cancellationToken);

    Task<bool> DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken);

    Task<PagedResult<EventRegistrant>> ListRegistrationsAsync(
        Guid eventId,
        EventRegistrationStatus? status,
        EventAttendanceStatus? attendanceStatus,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<EventRegistrationModel?> UpdateAttendanceAsync(
        Guid eventId,
        Guid registrationId,
        EventAttendanceStatus attendanceStatus,
        CancellationToken cancellationToken);

    Task<EventZoomSessionContext?> GetZoomSessionContextAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);

    Task<bool> TryClaimZoomMeetingAsync(
        Guid eventId,
        Guid sessionId,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task SaveZoomMeetingAsync(
        Guid eventId,
        Guid sessionId,
        EventZoomMeetingSave save,
        CancellationToken cancellationToken);
}
