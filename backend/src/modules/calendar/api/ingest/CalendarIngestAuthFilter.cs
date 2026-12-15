using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Calendar.Api.Ingest;

/// <summary>
/// Machine-to-machine authentication for the bridge. Customer/admin JWTs are
/// explicitly rejected so a human session can never post calendar data. The API
/// key is compared as a fixed-time SHA-256 digest and is never logged.
/// </summary>
public sealed class CalendarIngestAuthFilter(IOptions<CalendarOptions> options) : IEndpointFilter
{
    private const string DefaultHeaderName = "X-Calendar-Api-Key";
    private readonly CalendarIngestOptions _options = options.Value.Ingest;

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        var headerName = string.IsNullOrWhiteSpace(_options.ApiKeyHeader)
            ? DefaultHeaderName
            : _options.ApiKeyHeader.Trim();

        var provided = SensitiveHeaders.Get(httpContext, headerName)
            ?? httpContext.Request.Headers[headerName].ToString();
        if (!FixedTimeEquals(_options.ApiKey, provided))
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        return await next(context);
    }

    private static bool FixedTimeEquals(string expected, string provided)
    {
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }
}
