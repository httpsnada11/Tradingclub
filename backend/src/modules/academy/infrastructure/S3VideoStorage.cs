using System.Security.Cryptography;
using System.Text;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using MyBackend.Modules.Academy.Application;

namespace MyBackend.Modules.Academy.Infrastructure;

public interface IS3PresignClient
{
    string GetPreSignedURL(GetPreSignedUrlRequest request);
    Task<GetObjectMetadataResponse> GetObjectMetadataAsync(GetObjectMetadataRequest request, CancellationToken cancellationToken = default);
}

internal sealed class AmazonS3PresignClient(IAmazonS3 client) : IS3PresignClient
{
    public string GetPreSignedURL(GetPreSignedUrlRequest request) => client.GetPreSignedURL(request);
    public Task<GetObjectMetadataResponse> GetObjectMetadataAsync(GetObjectMetadataRequest request, CancellationToken cancellationToken = default)
        => client.GetObjectMetadataAsync(request, cancellationToken);
}

public sealed class S3VideoStorage : IVideoStorage, IDisposable
{
    private readonly IS3PresignClient _client;
    private readonly IDisposable? _disposable;
    private readonly VideoStorageOptions _options;
    private readonly ILogger<S3VideoStorage> _logger;

    public S3VideoStorage(VideoStorageOptions options, ILogger<S3VideoStorage> logger)
        : this(BuildClient(options), options, logger) { }

    private S3VideoStorage(IAmazonS3 client, VideoStorageOptions options, ILogger<S3VideoStorage> logger)
        : this(new AmazonS3PresignClient(client), options, logger, client) { }

    public S3VideoStorage(IS3PresignClient client, VideoStorageOptions options, ILogger<S3VideoStorage> logger, IDisposable? disposable = null)
    {
        _client = client;
        _options = options;
        _logger = logger;
        _disposable = disposable;
    }

    public Task<VideoPlaybackUrl> CreatePlaybackUrlAsync(string objectKey, CancellationToken cancellationToken)
    {
        ValidateObjectKey(objectKey);
        var expires = DateTime.UtcNow.AddSeconds(Math.Clamp(_options.PlaybackUrlTtlSeconds, 30, 3600));
        var url = _client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Expires = expires,
            Verb = HttpVerb.GET,
            Protocol = Protocol.HTTPS
        });
        _logger.LogDebug("Created academy playback URL for object key hash {KeyHash}.", Hash(objectKey));
        return Task.FromResult(new VideoPlaybackUrl(url, new DateTimeOffset(expires, TimeSpan.Zero)));
    }

    public Task<VideoUploadUrl> CreateUploadUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken)
    {
        ValidateObjectKey(objectKey);
        var expires = DateTime.UtcNow.AddSeconds(Math.Clamp(_options.UploadUrlTtlSeconds, 60, 3600));
        var url = _client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Expires = expires,
            Verb = HttpVerb.PUT,
            Protocol = Protocol.HTTPS,
            ContentType = contentType
        });
        _logger.LogInformation("Created academy upload URL for object key hash {KeyHash}.", Hash(objectKey));
        return Task.FromResult(new VideoUploadUrl(url, objectKey, new DateTimeOffset(expires, TimeSpan.Zero)));
    }

    public async Task<bool> DoesObjectExistAsync(string objectKey, CancellationToken cancellationToken)
    {
        ValidateObjectKey(objectKey);
        try
        {
            await _client.GetObjectMetadataAsync(new GetObjectMetadataRequest
            {
                BucketName = _options.Bucket,
                Key = objectKey
            }, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private static IAmazonS3 BuildClient(VideoStorageOptions options)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = options.Endpoint,
            ForcePathStyle = options.ForcePathStyle,
            AuthenticationRegion = options.Region
        };
        var creds = new BasicAWSCredentials(options.AccessKey, options.SecretKey);
        return new AmazonS3Client(creds, config);
    }

    internal static void ValidateObjectKey(string objectKey)
    {
        if (string.IsNullOrWhiteSpace(objectKey) || objectKey.Contains("..") || objectKey.StartsWith('/') || objectKey.StartsWith('\\'))
            throw new VideoStorageException("Invalid object key.");
    }

    internal static string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes)[..12].ToLowerInvariant();
    }

    public void Dispose() => _disposable?.Dispose();
}

