using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Zoom;
using MyBackend.Modules.Zoom.Domain;
using MyBackend.Modules.Zoom.Domain.Ports;
using MyBackend.Modules.Zoom.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class ZoomApiClientTests
{
    private static readonly Uri ApiBaseUri = new("https://zoom.api.example.test/v2");

    [Fact]
    public async Task CreateMeetingAsync_SendsAuthorizedPostAndReturnsMeeting()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler((_, _) => CreateMeetingResponse());
        var (client, factory, tokenProvider) = CreateClient(handler, expectedToken);
        var request = new ZoomMeetingCreateRequest(
            "Weekly session",
            2,
            "2026-01-02T10:00:00",
            45,
            "UTC",
            "Agenda");

        var result = await client.CreateMeetingAsync(request);

        Assert.Equal(123456789L, result.Id);
        Assert.Equal("meeting-uuid", result.Uuid);
        Assert.Equal("Weekly session", result.Topic);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal(ApiUri("users/me/meetings"), sent.RequestUri);
        Assert.Equal(ZoomApiClient.HttpClientName, factory.LastClientName);
        Assert.Equal("Bearer", sent.Authorization?.Scheme);
        Assert.Equal(expectedToken, sent.Authorization?.Parameter);
        Assert.Equal(1, tokenProvider.CallCount);

        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("Weekly session", body.RootElement.GetProperty("topic").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("type").GetInt32());
        Assert.Equal("2026-01-02T10:00:00", body.RootElement.GetProperty("start_time").GetString());
        Assert.Equal(45, body.RootElement.GetProperty("duration").GetInt32());
        Assert.Equal("UTC", body.RootElement.GetProperty("timezone").GetString());
        Assert.Equal("Agenda", body.RootElement.GetProperty("agenda").GetString());
    }

    [Fact]
    public async Task GetMeetingAsync_SendsGetToMeetingEndpoint()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler((_, _) => CreateMeetingResponse());
        var (client, _, tokenProvider) = CreateClient(handler, expectedToken);

        var result = await client.GetMeetingAsync(123456789L);

        Assert.Equal(123456789L, result.Id);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, sent.Method);
        Assert.Equal(ApiUri("meetings/123456789"), sent.RequestUri);
        Assert.Equal("Bearer", sent.Authorization?.Scheme);
        Assert.Equal(expectedToken, sent.Authorization?.Parameter);
        Assert.Equal(1, tokenProvider.CallCount);
    }

    [Fact]
    public async Task UpdateMeetingAsync_SendsPatchAndOmitsNullFields()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NoContent));
        var (client, _, _) = CreateClient(handler, expectedToken);
        var request = new ZoomMeetingUpdateRequest
        {
            Topic = "Updated session",
            Duration = 90
        };

        await client.UpdateMeetingAsync(123456789L, request);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Patch, sent.Method);
        Assert.Equal(ApiUri("meetings/123456789"), sent.RequestUri);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("Updated session", body.RootElement.GetProperty("topic").GetString());
        Assert.Equal(90, body.RootElement.GetProperty("duration").GetInt32());
        Assert.False(body.RootElement.TryGetProperty("start_time", out _));
        Assert.False(body.RootElement.TryGetProperty("timezone", out _));
    }

    [Fact]
    public async Task DeleteMeetingAsync_SendsDeleteToMeetingEndpoint()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NoContent));
        var (client, _, _) = CreateClient(handler, expectedToken);

        await client.DeleteMeetingAsync(123456789L);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Delete, sent.Method);
        Assert.Equal(ApiUri("meetings/123456789"), sent.RequestUri);
        Assert.Equal("Bearer", sent.Authorization?.Scheme);
        Assert.Equal(expectedToken, sent.Authorization?.Parameter);
    }

    [Fact]
    public async Task CreateMeetingAsync_WhenZoomReturnsError_ThrowsZoomApiExceptionWithSafeDetails()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler(
            (_, _) => CreateErrorResponse(HttpStatusCode.BadRequest, 124, "Invalid meeting"));
        var (client, _, _) = CreateClient(handler, expectedToken);

        var exception = await Assert.ThrowsAsync<ZoomApiException>(
            () => client.CreateMeetingAsync(new ZoomMeetingCreateRequest("Weekly session")));

        Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.Equal("124", exception.ErrorCode);
        Assert.Equal("Invalid meeting", exception.ErrorMessage);
        Assert.Contains("400", exception.Message);
        Assert.DoesNotContain(expectedToken, exception.Message);
    }

    [Fact]
    public async Task GetMeetingAsync_WhenUnauthorized_ThrowsZoomApiUnauthorizedException()
    {
        var expectedToken = CreateToken();
        var handler = new StubHttpMessageHandler(
            (_, _) => CreateErrorResponse(HttpStatusCode.Unauthorized, 124, "Unauthorized"));
        var (client, _, _) = CreateClient(handler, expectedToken);

        var exception = await Assert.ThrowsAsync<ZoomApiUnauthorizedException>(
            () => client.GetMeetingAsync(123456789L));

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.Contains("access token", exception.Message);
        Assert.DoesNotContain(expectedToken, exception.Message);
    }

    [Fact]
    public async Task GetMeetingAsync_WhenRequestTimesOut_ThrowsZoomApiTimeoutException()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new TaskCanceledException());
        var (client, _, _) = CreateClient(handler, CreateToken());

        await Assert.ThrowsAsync<ZoomApiTimeoutException>(
            () => client.GetMeetingAsync(123456789L));
    }

    [Fact]
    public async Task GetMeetingAsync_WhenResponseBodyInvalid_ThrowsZoomApiInvalidResponseException()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => CreateJsonResponse(HttpStatusCode.OK, "not-json"));
        var (client, _, _) = CreateClient(handler, CreateToken());

        await Assert.ThrowsAsync<ZoomApiInvalidResponseException>(
            () => client.GetMeetingAsync(123456789L));
    }

    [Fact]
    public void AddZoomModule_RegistersZoomApiClient()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Zoom:AccountId"] = "account-test",
                ["Zoom:ClientId"] = "client-test",
                ["Zoom:ClientSecret"] = "secret-test",
                ["Zoom:ApiBaseUrl"] = ApiBaseUri.ToString(),
                ["Zoom:UserId"] = "me",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddZoomModule(configuration);

        using var serviceProvider = services.BuildServiceProvider();

        Assert.IsType<ZoomApiClient>(serviceProvider.GetRequiredService<IZoomApiClient>());
    }

    private static Uri ApiUri(string path)
        => new($"{ApiBaseUri.ToString().TrimEnd('/')}/{path}");

    private static ZoomOptions CreateOptions()
        => new()
        {
            AccountId = "account-test",
            ClientId = "client-test",
            ClientSecret = "secret-test",
            TokenUrl = "https://oauth.zoom.example.test/token",
            ApiBaseUrl = ApiBaseUri.ToString(),
            UserId = "me",
            ApiTimeoutSeconds = 30,
            TokenExpiryBufferSeconds = 60
        };

    private static string CreateToken() => $"token-{Guid.NewGuid():N}";

    private static (
        ZoomApiClient Client,
        StubHttpClientFactory Factory,
        StubTokenProvider TokenProvider) CreateClient(
            HttpMessageHandler handler,
            string token,
            ZoomOptions? options = null)
    {
        var factory = new StubHttpClientFactory(handler);
        var tokenProvider = new StubTokenProvider(token);
        var client = new ZoomApiClient(
            Options.Create(options ?? CreateOptions()),
            factory,
            tokenProvider);
        return (client, factory, tokenProvider);
    }

    private static HttpResponseMessage CreateMeetingResponse()
        => CreateJsonResponse(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new
            {
                id = 123456789L,
                uuid = "meeting-uuid",
                topic = "Weekly session",
                type = 2,
                start_time = "2026-01-02T10:00:00",
                duration = 45,
                timezone = "UTC",
                agenda = "Agenda",
                status = "scheduled",
                host_id = "host-id",
                created_at = "2026-01-01T00:00:00Z"
            }));

    private static HttpResponseMessage CreateJsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static HttpResponseMessage CreateErrorResponse(HttpStatusCode statusCode, int code, string message)
        => CreateJsonResponse(
            statusCode,
            JsonSerializer.Serialize(new { code, message }));

    private sealed class StubTokenProvider(string token) : IZoomTokenProvider
    {
        public int CallCount { get; private set; }

        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount += 1;
            return Task.FromResult(token);
        }
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public string? LastClientName { get; private set; }

        public HttpClient CreateClient(string name)
        {
            LastClientName = name;
            return new HttpClient(handler, disposeHandler: false);
        }
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public List<RequestSnapshot> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(new RequestSnapshot(
                request.Method,
                request.RequestUri,
                request.Headers.Authorization,
                body));

            return handler(request, cancellationToken);
        }
    }

    private sealed record RequestSnapshot(
        HttpMethod Method,
        Uri? RequestUri,
        AuthenticationHeaderValue? Authorization,
        string Body);
}
