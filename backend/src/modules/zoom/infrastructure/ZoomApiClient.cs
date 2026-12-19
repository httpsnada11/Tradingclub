using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Zoom.Domain;
using MyBackend.Modules.Zoom.Domain.Ports;

namespace MyBackend.Modules.Zoom.Infrastructure;

public sealed class ZoomApiClient : IZoomApiClient
{
    public const string HttpClientName = "Zoom.Api";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ZoomOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IZoomTokenProvider _tokenProvider;

    public ZoomApiClient(
        IOptions<ZoomOptions> options,
        IHttpClientFactory httpClientFactory,
        IZoomTokenProvider tokenProvider)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _tokenProvider = tokenProvider;
    }

    public async Task<ZoomMeetingDetails> CreateMeetingAsync(
        ZoomMeetingCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Topic))
        {
            throw new ArgumentException("Topic is required.", nameof(request));
        }

        if (request.Type <= 0)
        {
            throw new ArgumentException("Type must be positive.", nameof(request));
        }

        if (request.Duration <= 0)
        {
            throw new ArgumentException("Duration must be positive.", nameof(request));
        }

        var path = $"/users/{Uri.EscapeDataString(GetUserId())}/meetings";
        using var response = await SendAsync(
            HttpMethod.Post,
            path,
            request,
            cancellationToken);

        await ThrowIfErrorAsync(response, cancellationToken);
        return await ReadMeetingAsync(response, cancellationToken);
    }

    public async Task<ZoomMeetingDetails> GetMeetingAsync(
        long meetingId,
        CancellationToken cancellationToken = default)
    {
        ValidateMeetingId(meetingId);

        using var response = await SendAsync(
            HttpMethod.Get,
            $"/meetings/{meetingId}",
            null,
            cancellationToken);

        await ThrowIfErrorAsync(response, cancellationToken);
        return await ReadMeetingAsync(response, cancellationToken);
    }

    public async Task UpdateMeetingAsync(
        long meetingId,
        ZoomMeetingUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateMeetingId(meetingId);

        if (!request.HasValues)
        {
            throw new ArgumentException("At least one meeting field is required.", nameof(request));
        }

        using var response = await SendAsync(
            HttpMethod.Patch,
            $"/meetings/{meetingId}",
            request,
            cancellationToken);

        await ThrowIfErrorAsync(response, cancellationToken);
    }

    public async Task DeleteMeetingAsync(
        long meetingId,
        CancellationToken cancellationToken = default)
    {
        ValidateMeetingId(meetingId);

        using var response = await SendAsync(
            HttpMethod.Delete,
            $"/meetings/{meetingId}",
            null,
            cancellationToken);

        await ThrowIfErrorAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(method, BuildUri(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = new StringContent(
                JsonSerializer.Serialize(body, body.GetType(), JsonOptions),
                Encoding.UTF8,
                "application/json");
        }

        var client = _httpClientFactory.CreateClient(HttpClientName);
        try
        {
            return await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ZoomApiTimeoutException("Zoom API request timed out.");
        }
        catch (HttpRequestException)
        {
            throw new ZoomApiException("Zoom API request failed.");
        }
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ZoomApiException("Zoom API access token was unavailable.");
        }

        return token;
    }

    private Uri BuildUri(string path)
    {
        var baseUrl = _options.ApiBaseUrl?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate($"{baseUrl}{path}", UriKind.Absolute, out var uri))
        {
            throw new ZoomConfigurationException("Zoom:ApiBaseUrl is missing or invalid.");
        }

        return uri;
    }

    private string GetUserId()
    {
        var userId = _options.UserId?.Trim();
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ZoomConfigurationException("Zoom:UserId is missing.");
        }

        return userId;
    }

    private static void ValidateMeetingId(long meetingId)
    {
        if (meetingId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(meetingId), "Meeting ID must be positive.");
        }
    }

    private static async Task ThrowIfErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var error = await ReadErrorAsync(response, cancellationToken);
        var statusCode = response.StatusCode;

        if (statusCode == HttpStatusCode.Unauthorized)
        {
            throw new ZoomApiUnauthorizedException(
                "Zoom API rejected the access token.",
                statusCode,
                error.Code,
                error.Message);
        }

        throw new ZoomApiException(
            BuildErrorMessage(statusCode, error),
            statusCode,
            error.Code,
            error.Message);
    }

    private static async Task<ZoomErrorInfo> ReadErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(json))
            {
                return ZoomErrorInfo.Empty;
            }

            var envelope = JsonSerializer.Deserialize<ZoomErrorEnvelope>(json, JsonOptions);
            if (envelope is null)
            {
                return ZoomErrorInfo.Empty;
            }

            return new ZoomErrorInfo(ReadCode(envelope.Code), ReadMessage(envelope));
        }
        catch (JsonException)
        {
            return ZoomErrorInfo.Empty;
        }
    }

    private static async Task<ZoomMeetingDetails> ReadMeetingAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string json;
        try
        {
            json = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ZoomApiTimeoutException("Zoom API request timed out.");
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ZoomApiInvalidResponseException("Zoom API response was empty.");
        }

        ZoomMeetingDetails? meeting;
        try
        {
            meeting = JsonSerializer.Deserialize<ZoomMeetingDetails>(json, JsonOptions);
        }
        catch (JsonException)
        {
            throw new ZoomApiInvalidResponseException("Zoom API response was invalid.");
        }

        if (meeting is null || meeting.Id <= 0 || string.IsNullOrWhiteSpace(meeting.Topic))
        {
            throw new ZoomApiInvalidResponseException("Zoom API response was invalid.");
        }

        return meeting;
    }

    private static string BuildErrorMessage(HttpStatusCode statusCode, ZoomErrorInfo error)
    {
        var message = $"Zoom API request failed with status {(int)statusCode}.";

        if (!string.IsNullOrWhiteSpace(error.Code))
        {
            message += $" Error code: {error.Code}.";
        }

        if (!string.IsNullOrWhiteSpace(error.Message))
        {
            message += $" Error: {error.Message}";
        }

        return message;
    }

    private static string? ReadCode(JsonElement code)
        => code.ValueKind switch
        {
            JsonValueKind.Number => code.GetRawText(),
            JsonValueKind.String => code.GetString(),
            _ => null
        };

    private static string? ReadMessage(ZoomErrorEnvelope envelope)
    {
        if (!string.IsNullOrWhiteSpace(envelope.Message))
        {
            return envelope.Message.Trim();
        }

        return envelope.Errors?
            .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error.Message))
            ?.Message
            ?.Trim();
    }

    private sealed record ZoomErrorInfo(string? Code, string? Message)
    {
        public static ZoomErrorInfo Empty { get; } = new(null, null);
    }

    private sealed class ZoomErrorEnvelope
    {
        [JsonPropertyName("code")]
        public JsonElement Code { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("errors")]
        public List<ZoomErrorDetail>? Errors { get; init; }
    }

    private sealed class ZoomErrorDetail
    {
        [JsonPropertyName("field")]
        public string? Field { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }
    }
}
