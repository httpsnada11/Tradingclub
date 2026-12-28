using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Zoom.Domain;
using MyBackend.Modules.Zoom.Domain.Ports;

namespace MyBackend.Modules.Zoom.Infrastructure;

public sealed class ZoomTokenProvider : IZoomTokenProvider
{
    public const string HttpClientName = "Zoom.Token";

    private readonly ZoomOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAtUtc;

    public ZoomTokenProvider(
        IOptions<ZoomOptions> options,
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (HasCachedToken())
        {
            return _accessToken!;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (HasCachedToken())
            {
                return _accessToken!;
            }

            ValidateConfiguration();

            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", EncodeBasicAuth());
            request.Content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "account_credentials",
                    ["account_id"] = _options.AccountId,
                });

            HttpResponseMessage response;
            try
            {
                response = await client.SendAsync(request, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ZoomTokenException("Zoom OAuth token request timed out.");
            }
            catch (HttpRequestException)
            {
                throw new ZoomTokenException("Zoom OAuth token request failed.");
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new ZoomTokenException($"Zoom OAuth token request failed with status {(int)response.StatusCode}.");
                }

                TokenResponse? payload;
                try
                {
                    payload = await response.Content.ReadFromJsonAsync<TokenResponse>(
                        cancellationToken: cancellationToken);
                }
                catch (JsonException)
                {
                    throw new ZoomTokenException("Zoom OAuth token response was invalid.");
                }

                if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken) || payload.ExpiresIn <= 0)
                {
                    throw new ZoomTokenException("Zoom OAuth token response was invalid.");
                }

                _accessToken = payload.AccessToken;
                _expiresAtUtc = _timeProvider.GetUtcNow().AddSeconds(payload.ExpiresIn);
                return _accessToken;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool HasCachedToken()
    {
        var buffer = TimeSpan.FromSeconds(Math.Max(0, _options.TokenExpiryBufferSeconds));
        return !string.IsNullOrWhiteSpace(_accessToken)
            && _expiresAtUtc - buffer > _timeProvider.GetUtcNow();
    }

    private void ValidateConfiguration()
    {
        var missing = new List<string>();

        if (string.IsNullOrWhiteSpace(_options.AccountId))
        {
            missing.Add("Zoom:AccountId");
        }

        if (string.IsNullOrWhiteSpace(_options.ClientId))
        {
            missing.Add("Zoom:ClientId");
        }

        if (string.IsNullOrWhiteSpace(_options.ClientSecret))
        {
            missing.Add("Zoom:ClientSecret");
        }

        if (missing.Count > 0)
        {
            throw new ZoomConfigurationException($"Missing Zoom configuration: {string.Join(", ", missing)}.");
        }
    }

    private string EncodeBasicAuth()
        => Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
