using MyBackend.Modules.Academy.Application;

namespace MyBackend.Modules.Academy.Infrastructure;

public sealed class DisabledVideoStorage : IVideoStorage
{
    private static VideoStorageNotConfiguredException NotConfigured()
        => new("Academy video storage is not configured.");

    public Task<VideoPlaybackUrl> CreatePlaybackUrlAsync(string objectKey, CancellationToken cancellationToken)
        => throw NotConfigured();

    public Task<VideoUploadUrl> CreateUploadUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken)
        => throw NotConfigured();

    public Task<bool> DoesObjectExistAsync(string objectKey, CancellationToken cancellationToken)
        => throw NotConfigured();
}
