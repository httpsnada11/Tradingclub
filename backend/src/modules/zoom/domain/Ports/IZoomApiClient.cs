using MyBackend.Modules.Zoom.Domain;

namespace MyBackend.Modules.Zoom.Domain.Ports;

public interface IZoomApiClient
{
    Task<ZoomMeetingDetails> CreateMeetingAsync(
        ZoomMeetingCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<ZoomMeetingDetails> GetMeetingAsync(
        long meetingId,
        CancellationToken cancellationToken = default);

    Task UpdateMeetingAsync(
        long meetingId,
        ZoomMeetingUpdateRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteMeetingAsync(
        long meetingId,
        CancellationToken cancellationToken = default);
}
