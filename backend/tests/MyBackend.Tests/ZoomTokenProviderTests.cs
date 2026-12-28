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

public sealed class ZoomTokenProviderTests
{
    private static readonly Uri TokenUri = new("https://oauth.zoom.example.test/token");

    [Fact]
    public async Task GetAccessTokenAsync_SendsAccountCredentialsGrantWithBasicAuth()
    {
        var options = CreateOptions();
        var expectedToken = CreateAccessToken();
        var handler = new StubHttpMessageHandler((_, _) => CreateTokenResponse(expectedToken, 3600));
        var (provider, factory) = CreateProvider(options, handler);

        await provider.GetAccessTokenAsync();

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(TokenUri, request.RequestUri);
        Assert.Equal(ZoomTokenProvider.HttpClientName, factory.LastClientName);

        var form = ParseForm(request.Body);
        Assert.Equal("account_credentials", form["grant_type"]);
        Assert.Equal(options.AccountId, form["account_id"]);

        var expectedBasic = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{options.ClientId}:{options.ClientSecret}"));
        Assert.Equal("Basic", request.Authorization?.Scheme);
        Assert.Equal(expectedBasic, request.Authorization?.Parameter);
    }

    [Fact]
    public async Task GetAccessTokenAsync_ReturnsAccessTokenFromSuccessfulResponse()
    {
        var expectedToken = CreateAccessToken();
        var handler = new StubHttpMessageHandler((_, _) => CreateTokenResponse(expectedToken, 3600));
        var (provider, _) = CreateProvider(CreateOptions(), handler);

        var token = await provider.GetAccessTokenAsync();

        Assert.Equal(expectedToken, token);
    }

    [Fact]
    public async Task GetAccessTokenAsync_CachesAccessToken()
    {
        var options = CreateOptions(bufferSeconds: 30);
        var expectedToken = CreateAccessToken();
        var handler = new StubHttpMessageHandler((_, _) => CreateTokenResponse(expectedToken, 60));
        var (provider, _) = CreateProvider(options, handler);

        var first = await provider.GetAccessTokenAsync();
        var second = await provider.GetAccessTokenAsync();

        Assert.Equal(expectedToken, first);
        Assert.Equal(first, second);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_RefreshesWhenTokenApproachesExpiry()
    {
        var clock = new MutableTimeProvider();
        var firstToken = CreateAccessToken();
        var secondToken = CreateAccessToken();
        var callCount = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            callCount += 1;
            return CreateTokenResponse(callCount == 1 ? firstToken : secondToken, 60);
        });
        var (provider, _) = CreateProvider(CreateOptions(bufferSeconds: 30), handler, clock);

        var first = await provider.GetAccessTokenAsync();
        clock.UtcNow += TimeSpan.FromSeconds(31);
        var second = await provider.GetAccessTokenAsync();

        Assert.Equal(firstToken, first);
        Assert.Equal(secondToken, second);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetAccessTokenAsync_RefreshesAfterTokenExpires()
    {
        var clock = new MutableTimeProvider();
        var firstToken = CreateAccessToken();
        var secondToken = CreateAccessToken();
        var callCount = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            callCount += 1;
            return CreateTokenResponse(callCount == 1 ? firstToken : secondToken, 60);
        });
        var (provider, _) = CreateProvider(CreateOptions(bufferSeconds: 5), handler, clock);

        var first = await provider.GetAccessTokenAsync();
        clock.UtcNow += TimeSpan.FromSeconds(61);
        var second = await provider.GetAccessTokenAsync();

        Assert.Equal(firstToken, first);
        Assert.Equal(secondToken, second);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetAccessTokenAsync_WhenConfigurationMissing_ThrowsAndDoesNotCallOAuth()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateTokenResponse(CreateAccessToken(), 3600));
        var (provider, _) = CreateProvider(new ZoomOptions { TokenUrl = TokenUri.ToString() }, handler);

        var exception = await Assert.ThrowsAsync<ZoomConfigurationException>(
            () => provider.GetAccessTokenAsync());

        Assert.Contains("Zoom:AccountId", exception.Message);
        Assert.Contains("Zoom:ClientId", exception.Message);
        Assert.Contains("Zoom:ClientSecret", exception.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_WhenOAuthFails_ThrowsZoomTokenException()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => CreateFailureResponse(HttpStatusCode.Unauthorized));
        var (provider, _) = CreateProvider(CreateOptions(), handler);

        await Assert.ThrowsAsync<ZoomTokenException>(() => provider.GetAccessTokenAsync());

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetAccessTokenAsync_WhenCancellationRequested_DoesNotCallOAuth()
    {
        var handler = new StubHttpMessageHandler((_, _) => CreateTokenResponse(CreateAccessToken(), 3600));
        var (provider, _) = CreateProvider(CreateOptions(), handler);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GetAccessTokenAsync(cancellation.Token));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void AddZoomModule_ReadsZoomConfigurationSectionAndRegistersProvider()
    {
        var accountId = $"account-{Guid.NewGuid():N}";
        var clientId = $"client-{Guid.NewGuid():N}";
        var clientSecret = $"secret-{Guid.NewGuid():N}";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Zoom:AccountId"] = accountId,
                ["Zoom:ClientId"] = clientId,
                ["Zoom:ClientSecret"] = clientSecret,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddZoomModule(configuration);

        using var serviceProvider = services.BuildServiceProvider();
        var options = serviceProvider.GetRequiredService<IOptions<ZoomOptions>>().Value;

        Assert.Equal(accountId, options.AccountId);
        Assert.Equal(clientId, options.ClientId);
        Assert.Equal(clientSecret, options.ClientSecret);
        Assert.IsType<ZoomTokenProvider>(serviceProvider.GetRequiredService<IZoomTokenProvider>());
    }

    private static ZoomOptions CreateOptions(int expiresInSeconds = 3600, int bufferSeconds = 30)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new ZoomOptions
        {
            AccountId = $"account-{suffix}",
            ClientId = $"client-{suffix}",
            ClientSecret = $"secret-{suffix}",
            TokenUrl = TokenUri.ToString(),
            TokenExpiryBufferSeconds = bufferSeconds,
        };
    }

    private static string CreateAccessToken() => $"token-{Guid.NewGuid():N}";

    private static (ZoomTokenProvider Provider, StubHttpClientFactory Factory) CreateProvider(
        ZoomOptions options,
        HttpMessageHandler handler,
        TimeProvider? timeProvider = null)
    {
        var factory = new StubHttpClientFactory(handler);
        var provider = new ZoomTokenProvider(
            Options.Create(options),
            factory,
            timeProvider ?? TimeProvider.System);
        return (provider, factory);
    }

    private static HttpResponseMessage CreateTokenResponse(string accessToken, int expiresIn)
    {
        var json = JsonSerializer.Serialize(new
        {
            access_token = accessToken,
            expires_in = expiresIn,
        });

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    private static HttpResponseMessage CreateFailureResponse(HttpStatusCode statusCode)
        => new(statusCode)
        {
            Content = new StringContent(
                "{\"error\":\"invalid_client\"}",
                Encoding.UTF8,
                "application/json"),
        };

    private static Dictionary<string, string> ParseForm(string body)
        => body
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                part => Uri.UnescapeDataString(part[0]),
                part => Uri.UnescapeDataString(part[1]));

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

    private sealed class MutableTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
