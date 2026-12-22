namespace MyBackend.Modules.Zoom.Domain.Ports;

public interface IZoomTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
