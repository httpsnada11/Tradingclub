using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Academy.Application;
using MyBackend.Modules.Academy.Infrastructure;

namespace MyBackend.Modules.Academy.Api;

public static class AcademyLocalVideoEndpoints
{
    public static IEndpointRouteBuilder MapAcademyLocalVideoApi(this IEndpointRouteBuilder app)
    {
        // LocalDisk dev/test only. Token is validated; no auth required because the signed URL is the capability.
        app.MapGet("/api/academy/local-video/{*objectKey}", async (
            string objectKey,
            [FromQuery] string? token,
            [FromQuery] long? exp,
            [FromQuery] int? upload,
            HttpContext http,
            IOptions<AcademyOptions> options,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            if (options.Value.VideoStorage.Provider != VideoStorageOptions.LocalProvider)
                return Results.NotFound();

            var storage = new LocalDiskVideoStorage(options.Value.VideoStorage, loggerFactory.CreateLogger<LocalDiskVideoStorage>());
            objectKey = Uri.UnescapeDataString(objectKey ?? string.Empty);
            if (string.IsNullOrWhiteSpace(token) || exp is null || !storage.ValidateToken(objectKey, token, exp.Value))
                return Results.Unauthorized();

            var path = storage.GetFullPath(objectKey);
            if (upload == 1)
            {
                // Local dev upload target.
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await using var fs = File.Create(path);
                await http.Request.Body.CopyToAsync(fs, ct);
                return Results.Ok(new { ok = true });
            }

            if (!File.Exists(path)) return Results.NotFound();
            var contentType = storage.GetContentType(objectKey);
            return Results.File(path, contentType, enableRangeProcessing: true);
        }).WithTags("Academy (local video)").ExcludeFromDescription();

        app.MapPut("/api/academy/local-video/{*objectKey}", async (
            string objectKey,
            [FromQuery] string? token,
            [FromQuery] long? exp,
            HttpContext http,
            IOptions<AcademyOptions> options,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            if (options.Value.VideoStorage.Provider != VideoStorageOptions.LocalProvider)
                return Results.NotFound();
            var storage = new LocalDiskVideoStorage(options.Value.VideoStorage, loggerFactory.CreateLogger<LocalDiskVideoStorage>());
            objectKey = Uri.UnescapeDataString(objectKey ?? string.Empty);
            if (string.IsNullOrWhiteSpace(token) || exp is null || !storage.ValidateToken(objectKey, token, exp.Value))
                return Results.Unauthorized();
            if (http.Request.ContentLength is long length && length > options.Value.VideoStorage.MaxUploadBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var path = storage.GetFullPath(objectKey);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var fs = File.Create(path);
            await http.Request.Body.CopyToAsync(fs, ct);
            return Results.Ok(new { ok = true });
        }).WithTags("Academy (local video)").ExcludeFromDescription();

        return app;
    }
}
