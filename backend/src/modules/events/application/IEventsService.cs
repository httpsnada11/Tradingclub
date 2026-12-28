using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;

namespace MyBackend.Modules.Events.Application;

public sealed class EventsValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public EventsValidationException(Dictionary<string, string[]> errors)
        : base("Events request validation failed.")
    {
        Errors = errors;
    }
}

public sealed class EventsNotFoundException : Exception
{
    public EventsNotFoundException(string message) : base(message) { }
}

public interface IEventsService
{
    Task<PagedResponseDto<EventListItemDto>> ListEventsAsync(
        EventListQuery query,
        string? currentUserId,
        CancellationToken cancellationToken);

    Task<EventDetailDto> GetEventAsync(
        string slug,
        string? currentUserId,
        CancellationToken cancellationToken);

    Task<EventRegistrationResponseDto> RegisterAsync(
        Guid eventId,
        RegisterForEventRequest request,
        string currentUserId,
        CancellationToken cancellationToken);

    Task<EventRegistrationResponseDto> CancelRegistrationAsync(
        Guid eventId,
        string currentUserId,
        CancellationToken cancellationToken);

    Task<AdminPagedResponseDto<AdminEventListItemDto>> ListAdminEventsAsync(
        AdminEventListQuery query,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> CreateEventAsync(
        CreateEventRequest request,
        string adminUserId,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> GetAdminEventAsync(
        Guid eventId,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> UpdateEventAsync(
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> PublishEventAsync(
        Guid eventId,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> CancelEventAsync(
        Guid eventId,
        CancellationToken cancellationToken);

    Task<AdminEventDetailDto> CompleteEventAsync(
        Guid eventId,
        CancellationToken cancellationToken);

    Task<AdminEventSessionDto> AddSessionAsync(
        Guid eventId,
        UpsertEventSessionRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminEventSessionDto>> BulkAddSessionsAsync(
        Guid eventId,
        BulkCreateEventSessionsRequest request,
        CancellationToken cancellationToken);

    Task<AdminEventSessionDto> UpdateSessionAsync(
        Guid eventId,
        Guid sessionId,
        UpsertEventSessionRequest request,
        CancellationToken cancellationToken);

    Task DeleteSessionAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);

    Task<AdminPagedResponseDto<AdminRegistrantDto>> ListRegistrationsAsync(
        Guid eventId,
        AdminRegistrationsQuery query,
        CancellationToken cancellationToken);

    Task<AdminRegistrantDto> UpdateAttendanceAsync(
        Guid eventId,
        Guid registrationId,
        UpdateAttendanceRequest request,
        CancellationToken cancellationToken);
}
