using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.SocialTrading.Application;

namespace MyBackend.Modules.SocialTrading.Infrastructure;

public sealed class StandaloneB2CopyAuthClient : IB2CopyAuthClient
{
    public const string HttpClientName = "social-trading-b2copy";
    private const int MaxResponseBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<SocialTradingB2CopyOptions> _options;
    private readonly ILogger<StandaloneB2CopyAuthClient> _logger;
    private readonly TimeProvider _clock;

    public StandaloneB2CopyAuthClient(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<SocialTradingB2CopyOptions> options,
        ILogger<StandaloneB2CopyAuthClient> logger,
        TimeProvider? clock = null)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<B2CopyAuthResult> GetAuthUrlAsync(B2CopyAuthRequest request, CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        var started = _clock.GetTimestamp();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(opt.EffectiveTimeoutSeconds()));
        var ct = timeoutCts.Token;

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            var endpoint = SocialTradingB2CopyOptions.BuildGetAuthUrl(opt.BaseUrl);
            using var content = new StringContent(JsonSerializer.Serialize(request, JsonOptions), Encoding.UTF8, "application/json");
            using var message = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            var statusCode = (int)response.StatusCode;
            if (statusCode is >= 300 and <= 399)
            {
                LogOutcome("upstream_redirect", statusCode, started);
                return new B2CopyAuthResult(B2CopyAuthResultKind.UpstreamError, statusCode, null, "UPSTREAM_REDIRECT");
            }
            if (!response.IsSuccessStatusCode)
            {
                LogOutcome("upstream_non_success", statusCode, started);
                return new B2CopyAuthResult(B2CopyAuthResultKind.UpstreamError, statusCode, null, "UPSTREAM_STATUS");
            }

            var body = await ReadBodyWithLimitAsync(response, MaxResponseBytes, ct).ConfigureAwait(false);
            if (body is null)
            {
                LogOutcome("upstream_body_too_large", statusCode, started);
                return new B2CopyAuthResult(B2CopyAuthResultKind.BadResponse, statusCode, null, "BODY_TOO_LARGE");
            }

            B2CopyApiResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<B2CopyApiResponse>(body, JsonOptions);
            }
            catch (JsonException)
            {
                LogOutcome("upstream_bad_json", statusCode, started);
                return new B2CopyAuthResult(B2CopyAuthResultKind.BadResponse, statusCode, null, "BAD_JSON");
            }

            if (parsed is null || parsed.Status != 200 || string.IsNullOrWhiteSpace(parsed.Data?.Url))
            {
                LogOutcome("upstream_invalid_payload", statusCode, started);
                return new B2CopyAuthResult(B2CopyAuthResultKind.BadResponse, statusCode, null, "INVALID_PAYLOAD");
            }

            LogOutcome("success", statusCode, started);
            return new B2CopyAuthResult(B2CopyAuthResultKind.Success, statusCode, parsed.Data.Url, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogOutcome("timeout", null, started);
            return new B2CopyAuthResult(B2CopyAuthResultKind.Timeout, null, null, "TIMEOUT");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            LogOutcome("http_error", null, started);
            return new B2CopyAuthResult(B2CopyAuthResultKind.UpstreamError, null, null, "HTTP_ERROR");
        }
        catch (SocketException)
        {
            LogOutcome("socket_error", null, started);
            return new B2CopyAuthResult(B2CopyAuthResultKind.UpstreamError, null, null, "SOCKET_ERROR");
        }
    }

    private static async Task<string?> ReadBodyWithLimitAsync(HttpResponseMessage response, int maxBytes, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false);
            if (read == 0) break;
            total += read;
            if (total > maxBytes) return null;
            ms.Write(buffer, 0, read);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private void LogOutcome(string outcome, int? upstreamStatusCode, long startedTimestamp)
    {
        var elapsedMs = (long)_clock.GetElapsedTime(startedTimestamp).TotalMilliseconds;
        _logger.LogInformation(
            "SocialTrading SSO B2COPY call outcome={Outcome} upstreamStatus={UpstreamStatus} elapsedMs={ElapsedMs}",
            outcome,
            upstreamStatusCode,
            elapsedMs);
    }

    private sealed class B2CopyApiResponse
    {
        [JsonPropertyName("status")]
        public int Status { get; set; }

        [JsonPropertyName("data")]
        public B2CopyApiData? Data { get; set; }
    }

    private sealed class B2CopyApiData
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }
    }
}
