namespace MyBackend.Modules.Academy.Application;

public sealed record VideoPlaybackUrl(string Url, DateTimeOffset ExpiresAtUtc);

public sealed record VideoUploadUrl(string Url, string ObjectKey, DateTimeOffset ExpiresAtUtc);

public class VideoStorageException : Exception
{
    public VideoStorageException(string message) : base(message) { }
    public VideoStorageException(string message, Exception inner) : base(message, inner) { }
}

public sealed class VideoStorageNotConfiguredException : VideoStorageException
{
    public VideoStorageNotConfiguredException(string message) : base(message) { }
}

public interface IVideoStorage
{
    Task<VideoPlaybackUrl> CreatePlaybackUrlAsync(string objectKey, CancellationToken cancellationToken);
    Task<VideoUploadUrl> CreateUploadUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken);
    Task<bool> DoesObjectExistAsync(string objectKey, CancellationToken cancellationToken);
}
