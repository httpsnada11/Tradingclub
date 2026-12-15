using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Calendar.Api.Ingest;

/// <summary>
/// Runs before model binding for calendar ingest. Rejects missing/wrong machine
/// credentials without reading the request body, and enforces the configured
/// body size limit before the payload is buffered.
/// </summary>
public sealed class CalendarIngestPreflightMiddleware(RequestDelegate next, IOptions<CalendarOptions> options)
{
    private const string DefaultHeaderName = "X-Calendar-Api-Key";
    private readonly CalendarIngestOptions _options = options.Value.Ingest;

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsIngestPost(context.Request))
        {
            await next(context);
            return;
        }

        var headerName = string.IsNullOrWhiteSpace(_options.ApiKeyHeader)
            ? DefaultHeaderName
            : _options.ApiKeyHeader.Trim();
        SensitiveHeaders.CaptureAndRedact(context, headerName);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var maxBodyBytes = (long)Math.Max(1, _options.MaxBodyBytes);
        var length = context.Request.ContentLength;
        if (length.HasValue && length.Value > maxBodyBytes)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status413PayloadTooLarge,
                "Calendar batch is too large.",
                $"The request body may be at most {maxBodyBytes} bytes.");
            return;
        }

        var maxRequestBodySizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (maxRequestBodySizeFeature is not null && !maxRequestBodySizeFeature.IsReadOnly)
        {
            maxRequestBodySizeFeature.MaxRequestBodySize = maxBodyBytes;
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var provided = SensitiveHeaders.Get(context, headerName);
        if (!FixedTimeEquals(_options.ApiKey, provided))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        context.Request.Body = new SizeLimitedReadStream(context.Request.Body, maxBodyBytes);

        try
        {
            context.Request.EnableBuffering();
            await next(context);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            await WriteProblemAsync(
                context,
                StatusCodes.Status413PayloadTooLarge,
                "Calendar batch is too large.",
                $"The request body may be at most {maxBodyBytes} bytes.");
        }
        catch (InvalidDataException)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            await WriteProblemAsync(
                context,
                StatusCodes.Status413PayloadTooLarge,
                "Calendar batch is too large.",
                $"The request body may be at most {maxBodyBytes} bytes.");
        }
    }

    private static bool IsIngestPost(HttpRequest request)
        => HttpMethods.IsPost(request.Method)
            && request.Path.Equals("/api/calendar/ingest", StringComparison.OrdinalIgnoreCase);

    private static bool FixedTimeEquals(string expected, string? provided)
    {
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided ?? string.Empty));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }

    private static Task WriteProblemAsync(HttpContext context, int statusCode, string title, string detail)
        => Results.Problem(title: title, detail: detail, statusCode: statusCode)
            .ExecuteAsync(context);

    private sealed class SizeLimitedReadStream(Stream inner, long maxBytes) : Stream
    {
        private long _total;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }

        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            Track(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken);
            Track(read);
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            var read = await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken);
            Track(read);
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private void Track(int read)
        {
            if (read <= 0) return;
            _total += read;
            if (_total > maxBytes)
            {
                throw new InvalidDataException("Request body exceeds the configured limit.");
            }
        }
    }
}
