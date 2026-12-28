using System.Net;

namespace MyBackend.Modules.Zoom.Domain;

public sealed class ZoomConfigurationException : InvalidOperationException
{
    public ZoomConfigurationException(string message)
        : base(message)
    {
    }
}

public sealed class ZoomTokenException : Exception
{
    public ZoomTokenException(string message)
        : base(message)
    {
    }
}

public class ZoomApiException : Exception
{
    public ZoomApiException(
        string message,
        HttpStatusCode? statusCode = null,
        string? errorCode = null,
        string? errorMessage = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    public HttpStatusCode? StatusCode { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }
}

public sealed class ZoomApiUnauthorizedException : ZoomApiException
{
    public ZoomApiUnauthorizedException(
        string message,
        HttpStatusCode statusCode,
        string? errorCode = null,
        string? errorMessage = null)
        : base(message, statusCode, errorCode, errorMessage)
    {
    }
}

public sealed class ZoomApiTimeoutException : ZoomApiException
{
    public ZoomApiTimeoutException(string message)
        : base(message)
    {
    }
}

public sealed class ZoomApiInvalidResponseException : ZoomApiException
{
    public ZoomApiInvalidResponseException(string message)
        : base(message)
    {
    }
}
