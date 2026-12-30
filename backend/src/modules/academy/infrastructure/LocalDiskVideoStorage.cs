using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using MyBackend.Modules.Academy.Application;

namespace MyBackend.Modules.Academy.Infrastructure;

public sealed class LocalDiskVideoStorage : IVideoStorage
{
    private readonly VideoStorageOptions _options;
    private readonly string _root;
    private readonly ILogger<LocalDiskVideoStorage> _logger;
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public LocalDiskVideoStorage(VideoStorageOptions options, ILogger<LocalDiskVideoStorage> logger, string? contentRoot = null)
    {
        _options = options;
        _logger = logger;
        _root = Path.GetFullPath(Path.IsPathRooted(options.LocalRoot)
            ? options.LocalRoot
            : Path.Combine(contentRoot ?? Directory.GetCurrentDirectory(), options.LocalRoot));
        Directory.CreateDirectory(_root);
    }

    public Task<VideoPlaybackUrl> CreatePlaybackUrlAsync(string objectKey, CancellationToken cancellationToken)
    {
        S3VideoStorage.ValidateObjectKey(objectKey);
        var expires = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(_options.PlaybackUrlTtlSeconds, 30, 3600));
        var token = CreateToken(objectKey, expires, _options.PlaybackTokenKey);
        var encodedKey = Uri.EscapeDataString(objectKey);
        var encodedToken = Uri.EscapeDataString(token);
        var encodedExp = Uri.EscapeDataString(expires.ToUnixTimeSeconds().ToString());
        var url = $"{PublicBaseUrl()}/api/academy/local-video/{encodedKey}?token={encodedToken}&exp={encodedExp}";
        return Task.FromResult(new VideoPlaybackUrl(url, expires));
    }

    public Task<VideoUploadUrl> CreateUploadUrlAsync(string objectKey, string contentType, CancellationToken cancellationToken)
    {
        S3VideoStorage.ValidateObjectKey(objectKey);
        var expires = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(_options.UploadUrlTtlSeconds, 60, 3600));
        var token = CreateToken(objectKey, expires, _options.PlaybackTokenKey);
        var encodedKey = Uri.EscapeDataString(objectKey);
        var encodedToken = Uri.EscapeDataString(token);
        var encodedExp = Uri.EscapeDataString(expires.ToUnixTimeSeconds().ToString());
        var url = $"{PublicBaseUrl()}/api/academy/local-video/{encodedKey}?token={encodedToken}&exp={encodedExp}&upload=1";
        return Task.FromResult(new VideoUploadUrl(url, objectKey, expires));
    }

    public Task<bool> DoesObjectExistAsync(string objectKey, CancellationToken cancellationToken)
    {
        S3VideoStorage.ValidateObjectKey(objectKey);
        return Task.FromResult(File.Exists(GetFullPath(objectKey)));
    }

    public bool ValidateToken(string objectKey, string token, long expUnixSeconds)
    {
        var expires = DateTimeOffset.FromUnixTimeSeconds(expUnixSeconds);
        if (expires < DateTimeOffset.UtcNow) return false;
        var expected = CreateToken(objectKey, expires, _options.PlaybackTokenKey);
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(token));
    }

    public string GetFullPath(string objectKey)
    {
        S3VideoStorage.ValidateObjectKey(objectKey);
        var combined = Path.GetFullPath(Path.Combine(_root, objectKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!combined.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new VideoStorageException("Invalid object key.");
        return combined;
    }

    public string GetContentType(string objectKey)
        => ContentTypes.TryGetContentType(objectKey, out var contentType) ? contentType : "application/octet-stream";

    private string PublicBaseUrl()
        => string.IsNullOrWhiteSpace(_options.PublicBaseUrl) ? string.Empty : _options.PublicBaseUrl.TrimEnd('/');

    public static string CreateToken(string objectKey, DateTimeOffset expires, string key)
    {
        var payload = $"{objectKey}\n{expires.ToUnixTimeSeconds()}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}

