using MyBackend.Modules.Events.Domain;

namespace MyBackend.Modules.Events.Application;

public interface IEventsZoomService
{
    Task<EventZoomMeetingStatus> CreateMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);

    Task<EventZoomMeetingStatus> GetMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);

    Task<EventZoomMeetingStatus> UpdateMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);

    Task DeleteMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken);
}
