using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.SocialTrading;
using MyBackend.Modules.SocialTrading.Application;
using MyBackend.Modules.SocialTrading.Infrastructure;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

[CollectionDefinition("HostProcessEnv", DisableParallelization = true)]
public sealed class HostProcessEnvCollection;

[Collection("HostProcessEnv")]
public sealed class SocialTradingSsoApiTests
{
    private const string JwtKey = "TEST_ONLY_SOCIAL_TRADING_JWT_KEY_32_CHARS_MIN";
    private const string JwtIssuer = "TradingClub";
    private const string JwtAudience = "TradingClubWeb";

    [Fact]
    public async Task Success_returns_fresh_url_shape_and_calls_b2copy_with_expected_payload()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token-abc-123\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", accountId: Guid.Parse("11111111-1111-1111-1111-111111111111"), login: 77632289, server: "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        request.Headers.TryAddWithoutValidation("X-Caller-Custom", "do-not-forward");
        request.Headers.TryAddWithoutValidation("Cookie", "xmarkets_token=caller-cookie");
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoStore(response);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(JsonValueKind.Object, json.ValueKind);
        Assert.Single(json.EnumerateObject());
        Assert.Equal("https://copy.mymaamarkets.com/token-abc-123", json.GetProperty("url").GetString());

        var call = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("https://b2copy.example.test/api/v1/standalone/auth/getAuthUrl", call.Uri!.ToString());
        var body = JsonDocument.Parse(call.Body!).RootElement;
        Assert.Equal(3, body.EnumerateObject().Count());
        Assert.Equal("77632289", body.GetProperty("account_id").GetString());
        Assert.Equal(JsonValueKind.String, body.GetProperty("account_id").ValueKind);
        Assert.Equal("1", body.GetProperty("investment_platform_id").GetString());
        Assert.Equal("TEST_SECRET_VALUE", body.GetProperty("secret_key").GetString()); // test-only, proves wire format
        Assert.False(call.Headers.ContainsKey("Authorization"));
        Assert.False(call.Headers.ContainsKey("Cookie"));
        Assert.False(call.Headers.ContainsKey("X-Caller-Custom"));

        // never log secret/url/token/host
        Assert.DoesNotContain(host.Logs.Snapshot(), e =>
            e.Message.Contains("TEST_SECRET_VALUE", StringComparison.Ordinal) ||
            e.Message.Contains("token-abc-123", StringComparison.Ordinal) ||
            e.Message.Contains("secret_key", StringComparison.Ordinal) ||
            e.Message.Contains("copy.mymaamarkets.com", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(host.Logs.Snapshot(), e => e.Message.Contains("outcome=") && e.Message.Contains("upstreamStatus=") && e.Message.Contains("elapsedMs="));
    }

    [Fact]
    public async Task No_jwt_returns_401_and_no_upstream_call()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);

        var response = await host.Client.GetAsync("/api/social-trading/auth-url");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Admin_token_returns_403()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "admin-1", UserRoles.Admin, UserAudiences.Admin);

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(handler.Requests);
    }
    [Fact]
    public async Task Another_users_accountId_returns_404_with_zero_upstream_calls()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        var otherId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        await host.SeedAccountAsync("other-user", otherId, 99999999, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, $"/api/social-trading/auth-url?accountId={otherId}", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertNoStore(response);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("ACCOUNT_NOT_FOUND", json.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Login_and_account_id_query_params_are_ignored()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token-abc-123\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("11111111-1111-1111-1111-111111111111"), 77632289, "MaaMarkets-Live", isActive: true);
        await host.SeedAccountAsync("other-user", Guid.Parse("22222222-2222-2222-2222-222222222222"), 11111111, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url?account_id=11111111&login=11111111", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var call = Assert.Single(handler.Requests);
        var body = JsonDocument.Parse(call.Body!).RootElement;
        Assert.Equal("77632289", body.GetProperty("account_id").GetString());
    }

    [Theory]
    [InlineData(false, null, null, "MaaMarkets-Live")]
    [InlineData(true, 0L, "MaaMarkets-Live", "MaaMarkets-Live")]
    [InlineData(true, 123L, "", "MaaMarkets-Live")]
    [InlineData(true, 123L, "Other-Server", "MaaMarkets-Live")]
    public async Task Missing_or_ineligible_owned_account_returns_404_no_linked(bool seed, long? login, string? server, string allowed)
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true, allowedServers: new[] { allowed });
        if (seed)
        {
            await host.SeedAccountAsync("user-1", Guid.Parse("33333333-3333-3333-3333-333333333333"), login, server, isActive: true);
        }

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("NO_LINKED_MT_ACCOUNT", json.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Revoked_only_account_returns_404()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("44444444-4444-4444-4444-444444444444"), 12345, "MaaMarkets-Live", isActive: true, revoked: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NO_LINKED_MT_ACCOUNT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Shared_login_across_two_users_is_refused()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("55555555-5555-5555-5555-555555555555"), 7777, "MaaMarkets-Live", isActive: true);
        await host.SeedAccountAsync("user-2", Guid.Parse("66666666-6666-6666-6666-666666666666"), 7777, "MaaMarkets-Live", isActive: false);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NO_LINKED_MT_ACCOUNT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Selection_prefers_active_eligible_then_most_recently_synced()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        var older = Guid.Parse("77777777-7777-7777-7777-777777777771");
        var active = Guid.Parse("77777777-7777-7777-7777-777777777772");
        await host.SeedAccountAsync("user-1", older, 1001, "MaaMarkets-Live", isActive: false, lastHeartbeatUtc: DateTime.UtcNow);
        await host.SeedAccountAsync("user-1", active, 1002, "MaaMarkets-Live", isActive: true, lastHeartbeatUtc: DateTime.UtcNow.AddMinutes(-10));

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonDocument.Parse(Assert.Single(handler.Requests).Body!).RootElement;
        Assert.Equal("1002", body.GetProperty("account_id").GetString());

        // no active row -> pick most recently synced
        handler.Reset();
        await using var host2 = await TestHost.CreateAsync(handler, configured: true);
        await host2.SeedAccountAsync("user-1", Guid.Parse("88888888-8888-8888-8888-888888888881"), 2001, "MaaMarkets-Live", isActive: false, lastHeartbeatUtc: DateTime.UtcNow.AddMinutes(-30));
        await host2.SeedAccountAsync("user-1", Guid.Parse("88888888-8888-8888-8888-888888888882"), 2002, "MaaMarkets-Live", isActive: false, lastHeartbeatUtc: DateTime.UtcNow.AddMinutes(-1));
        using var request2 = host2.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response2 = await host2.Client.SendAsync(request2);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);
        var body2 = JsonDocument.Parse(Assert.Single(handler.Requests).Body!).RootElement;
        Assert.Equal("2002", body2.GetProperty("account_id").GetString());
    }
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Upstream_http_error_maps_to_502(HttpStatusCode upstream)
    {
        var handler = new CapturingHandler(_ => JsonResponse(upstream, "{\"error\":\"bad\"}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("99999999-9999-9999-9999-999999999999"), 5001, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B2COPY_UPSTREAM_ERROR", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Redirect_response_is_not_followed_and_returns_502()
    {
        var callCount = 0;
        var handler = new CapturingHandler(_ =>
        {
            callCount++;
            var resp = new HttpResponseMessage(HttpStatusCode.Found);
            resp.Headers.Location = new Uri("https://evil.example/steal");
            return resp;
        });
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"), 5002, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B2COPY_UPSTREAM_ERROR", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Equal(1, callCount);
    }

    [Theory]
    [InlineData("{not-json")]
    [InlineData("{\"status\":500,\"data\":{\"url\":\"https://copy.mymaamarkets.com/t\"}}")]
    [InlineData("{\"status\":200,\"data\":{}}")]
    [InlineData("{\"status\":200}")]
    [InlineData("{\"status\":200,\"data\":{\"url\":\"\"}}")]
    public async Task Bad_upstream_payload_returns_502(string payload)
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, payload));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), 5003, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B2COPY_UPSTREAM_ERROR", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
    }
    [Fact]
    public async Task Explicit_accountId_owned_but_not_eligible_returns_404_account_not_found()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        var id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3");
        await host.SeedAccountAsync("user-1", id, 5004, "Other-Server", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, $"/api/social-trading/auth-url?accountId={id}", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("ACCOUNT_NOT_FOUND", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Timeout_returns_504()
    {
        var handler = new CapturingHandler(async (HttpRequestMessage _) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            return JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}");
        });
        await using var host = await TestHost.CreateAsync(handler, configured: true, timeoutSeconds: 2);
        await host.SeedAccountAsync("user-1", Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1"), 6001, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.Equal("B2COPY_TIMEOUT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
    }

    [Fact]
    public async Task TaskCanceledException_from_upstream_maps_to_504()
    {
        var handler = new CapturingHandler((Func<HttpRequestMessage, HttpResponseMessage>)(_ => throw new TaskCanceledException("upstream cancelled")));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbc1"), 6010, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.Equal("B2COPY_TIMEOUT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        AssertNoStore(response);
    }

    [Fact]
    public async Task Explicit_revoked_or_disallowed_accountId_returns_404_account_not_found()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        var revokedId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5");
        await host.SeedAccountAsync("user-1", revokedId, 6011, "MaaMarkets-Live", isActive: true, revoked: true);

        using var request = host.CreateRequest(HttpMethod.Get, $"/api/social-trading/auth-url?accountId={revokedId}", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("ACCOUNT_NOT_FOUND", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 2)]
    [InlineData(3, 3)]
    [InlineData(15, 15)]
    [InlineData(60, 15)]
    public void TimeoutSeconds_is_clamped(int configured, int expected)
    {
        Assert.Equal(expected, new SocialTradingB2CopyOptions { TimeoutSeconds = configured }.EffectiveTimeoutSeconds());
    }

    [Theory]
    [InlineData("http://b2copy.example.test", "copy.mymaamarkets.com")]
    [InlineData("https://user:pw@b2copy.example.test", "copy.mymaamarkets.com")]
    [InlineData("https://b2copy.example.test", "https://copy.mymaamarkets.com")]
    [InlineData("https://b2copy.example.test", "copy.mymaamarkets.com:443")]
    [InlineData("https://b2copy.example.test", "copy.mymaamarkets.com/path")]
    public async Task Invalid_baseurl_or_allowedhost_returns_503(string baseUrl, string allowedHost)
    {
        var extra = new Dictionary<string, string?>
        {
            ["SocialTrading:B2Copy:BaseUrl"] = baseUrl,
            ["SocialTrading:B2Copy:AllowedHost"] = allowedHost,
        };
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true, extraConfig: extra);
        await host.SeedAccountAsync("user-1", Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbc2"), 6012, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("SSO_NOT_CONFIGURED", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        AssertNoStore(response);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task HttpRequestException_returns_502()
    {
        var handler = new CapturingHandler((Func<HttpRequestMessage, HttpResponseMessage>)(_ => throw new HttpRequestException("boom")));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2"), 6002, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B2COPY_UPSTREAM_ERROR", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
    }

    [Theory]
    [InlineData("http://copy.mymaamarkets.com/token")]
    [InlineData("https://evil.example/token")]
    [InlineData("https://copy.mymaamarkets.com.evil.example/token")]
    [InlineData("https://sub.copy.mymaamarkets.com/token")]
    [InlineData("https://user@copy.mymaamarkets.com/token")]
    [InlineData("https://copy.mymaamarkets.com:8443/token")]
    [InlineData("https://copy.mymaamarkets.com/")]
    [InlineData("https://copy.mymaamarkets.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    public async Task Unsafe_returned_url_is_rejected_as_502(string badUrl)
    {
        var payload = JsonSerializer.Serialize(new { status = 200, data = new { url = badUrl } });
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, payload));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb3"), 6003, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B2COPY_UPSTREAM_ERROR", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
    }

    [Fact]
    public async Task Feature_disabled_returns_503_with_zero_upstream_calls()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: false);
        await host.SeedAccountAsync("user-1", Guid.Parse("cccccccc-cccc-cccc-cccc-ccccccccccc1"), 7001, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("SSO_NOT_CONFIGURED", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("Enabled")]
    [InlineData("BaseUrl")]
    [InlineData("SecretKey")]
    [InlineData("InvestmentPlatformId")]
    [InlineData("AllowedHost")]
    [InlineData("AllowedBrokerServers")]
    public async Task Partially_configured_returns_503(string missingKey)
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        var overrides = new Dictionary<string, string?>
        {
            ["SocialTrading:B2Copy:Enabled"] = "true",
            ["SocialTrading:B2Copy:BaseUrl"] = "https://b2copy.example.test",
            ["SocialTrading:B2Copy:SecretKey"] = "TEST_SECRET_VALUE",
            ["SocialTrading:B2Copy:InvestmentPlatformId"] = "1",
            ["SocialTrading:B2Copy:AllowedHost"] = "copy.mymaamarkets.com",
            ["SocialTrading:B2Copy:AllowedBrokerServers:0"] = "MaaMarkets-Live",
        };
        overrides["SocialTrading:B2Copy:" + missingKey] = missingKey switch
        {
            "Enabled" => "false",
            "AllowedBrokerServers" => "",
            _ => ""
        };
        if (missingKey == "AllowedBrokerServers")
        {
            overrides.Remove("SocialTrading:B2Copy:AllowedBrokerServers:0");
            overrides["SocialTrading:B2Copy:AllowedBrokerServers"] = "";
        }

        await using var host = await TestHost.CreateAsync(handler, configured: false, extraConfig: overrides);
        await host.SeedAccountAsync("user-1", Guid.Parse("cccccccc-cccc-cccc-cccc-ccccccccccc2"), 7002, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("SSO_NOT_CONFIGURED", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Rate_limit_returns_429()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        var extra = new Dictionary<string, string?> { ["SocialTrading:B2Copy:RateLimitPerMinute"] = "2" };
        await using var host = await TestHost.CreateAsync(handler, configured: true, extraConfig: extra);
        await host.SeedAccountAsync("user-1", Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), 8001, "MaaMarkets-Live", isActive: true);

        for (var i = 0; i < 2; i++)
        {
            using var okReq = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
            var ok = await host.Client.SendAsync(okReq);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using var limitedReq = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var limited = await host.Client.SendAsync(limitedReq);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("RATE_LIMITED", JsonDocument.Parse(await limited.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
    }
    [Fact]
    public async Task Ownership_verifier_blocks_in_production_when_not_disabled()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true, environmentName: "Production");
        await host.SeedAccountAsync("user-1", Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee1"), 9001, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NO_LINKED_MT_ACCOUNT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Ownership_verifier_allows_in_development()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true, environmentName: "Development");
        await host.SeedAccountAsync("user-1", Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee2"), 9002, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Ownership_check_disabled_allows_even_in_production()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        var extra = new Dictionary<string, string?> { ["SocialTrading:B2Copy:OwnershipCheck"] = "Disabled" };
        await using var host = await TestHost.CreateAsync(handler, configured: true, environmentName: "Production", extraConfig: extra);
        await host.SeedAccountAsync("user-1", Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee3"), 9003, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(handler.Requests);
        Assert.Contains(host.Logs.Snapshot(), e => e.Message.Contains("ownership check explicitly disabled", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(host.Logs.Snapshot(), e => e.Message.Contains("TEST_SECRET_VALUE") || e.Message.Contains("token-abc-123"));
    }

    [Fact]
    public async Task Business_failures_never_return_401()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: false);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
    [Fact]
    public async Task Ownership_verifier_blocks_in_staging_when_not_disabled()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true, environmentName: "Staging");
        await host.SeedAccountAsync("user-1", Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeee4"), 9004, "MaaMarkets-Live", isActive: true);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NO_LINKED_MT_ACCOUNT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public async Task Host_starts_unconfigured_and_endpoint_returns_503(string environmentName)
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: false, environmentName: environmentName);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("SSO_NOT_CONFIGURED", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Unsynced_pairing_slot_returns_404_no_linked()
    {
        var handler = new CapturingHandler(_ => JsonResponse(HttpStatusCode.OK, "{\"status\":200,\"data\":{\"url\":\"https://copy.mymaamarkets.com/token\"}}"));
        await using var host = await TestHost.CreateAsync(handler, configured: true);
        await host.SeedAccountAsync("user-1", Guid.Parse("ffffffff-ffff-ffff-ffff-fffffffffff1"), login: null, server: null, isActive: false, revoked: false);

        using var request = host.CreateRequest(HttpMethod.Get, "/api/social-trading/auth-url", "user-1", UserRoles.Customer, UserAudiences.Customer);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NO_LINKED_MT_ACCOUNT", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error_code").GetString());
        Assert.Empty(handler.Requests);
    }

    private sealed class NoOpMigrator : Microsoft.EntityFrameworkCore.Migrations.IMigrator
    {
        public void Migrate(string? targetMigration = null) { }
        public Task MigrateAsync(string? targetMigration = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public string GenerateScript(string? fromMigration = null, string? toMigration = null, Microsoft.EntityFrameworkCore.Migrations.MigrationsSqlGenerationOptions options = Microsoft.EntityFrameworkCore.Migrations.MigrationsSqlGenerationOptions.Default) => string.Empty;
        public bool HasPendingModelChanges() => false;
    }

    private static void AssertNoStore(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Cache-Control", out var values), "Cache-Control header missing");
        var raw = string.Join(",", values);
        Assert.Contains("no-store", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("private", raw, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class InMemoryDbContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(CreateDbContext());
    }

    private sealed class TestHost : IAsyncDisposable
    {
        public WebApplicationFactory<Program> Factory { get; }
        public HttpClient Client { get; }
        public CapturingLoggerProvider Logs { get; }
        private readonly IServiceProvider _services;
        private readonly ServiceProvider _internalEfProvider;

        private TestHost(WebApplicationFactory<Program> factory, HttpClient client, CapturingLoggerProvider logs, IServiceProvider services, ServiceProvider internalEfProvider)
        {
            Factory = factory; Client = client; Logs = logs; _services = services; _internalEfProvider = internalEfProvider;
        }

        public static Task<TestHost> CreateAsync(
            CapturingHandler handler,
            bool configured,
            string environmentName = "Testing",
            int? timeoutSeconds = null,
            string[]? allowedServers = null,
            Dictionary<string, string?>? extraConfig = null)
        {
            var dbName = "social-trading-sso-" + Guid.NewGuid().ToString("N");
            var logs = new CapturingLoggerProvider();
            var isProdLike = environmentName is "Production" or "Staging";

            var envVars = new Dictionary<string, string?>
            {
                ["DOTNET_ENVIRONMENT"] = environmentName,
                ["ASPNETCORE_ENVIRONMENT"] = environmentName,
                ["ConnectionStrings__DefaultConnection"] = "Host=localhost;Database=social-trading-test;Username=test;Password=UnitTestPass1",
                ["Jwt__Issuer"] = JwtIssuer,
                ["Jwt__Audience"] = JwtAudience,
                ["Jwt__Key"] = JwtKey,
                ["Calendar__Provider"] = isProdLike ? "ShowMyTrades" : "Mock",
                ["News__Provider"] = isProdLike ? "Finnhub" : "Mock",
                ["News__Finnhub__ApiKey"] = "test-finnhub-key",
                ["SeedAdmin__Password"] = "NotTheDefaultPassword!42",
                ["Academy__VideoStorage__Provider"] = isProdLike ? "" : "LocalDisk",
            };

            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = envVars["ConnectionStrings__DefaultConnection"],
                ["Jwt:Issuer"] = JwtIssuer,
                ["Jwt:Audience"] = JwtAudience,
                ["Jwt:Key"] = JwtKey,
                ["Calendar:Provider"] = envVars["Calendar__Provider"],
                ["News:Provider"] = envVars["News__Provider"],
                ["News:Finnhub:ApiKey"] = "test-finnhub-key",
                ["SeedAdmin:Password"] = "NotTheDefaultPassword!42",
            };
            if (configured)
            {
                settings["SocialTrading:B2Copy:Enabled"] = "true";
                settings["SocialTrading:B2Copy:BaseUrl"] = "https://b2copy.example.test";
                settings["SocialTrading:B2Copy:SecretKey"] = "TEST_SECRET_VALUE";
                settings["SocialTrading:B2Copy:InvestmentPlatformId"] = "1";
                settings["SocialTrading:B2Copy:AllowedHost"] = "copy.mymaamarkets.com";
                var servers = allowedServers ?? new[] { "MaaMarkets-Live" };
                for (var i = 0; i < servers.Length; i++) settings[$"SocialTrading:B2Copy:AllowedBrokerServers:{i}"] = servers[i];
                if (timeoutSeconds.HasValue) settings["SocialTrading:B2Copy:TimeoutSeconds"] = timeoutSeconds.Value.ToString();
            }
            if (extraConfig != null)
            {
                foreach (var kv in extraConfig) settings[kv.Key] = kv.Value;
            }

            var efServices = new ServiceCollection();
            efServices.AddEntityFrameworkInMemoryDatabase();
            efServices.AddSingleton<Microsoft.EntityFrameworkCore.Migrations.IMigrator, NoOpMigrator>();
            var internalEfProvider = efServices.BuildServiceProvider();
            var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(dbName)
                .UseInternalServiceProvider(internalEfProvider)
                .Options;

            var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environmentName);
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<DbContextOptions>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<IDbContextFactory<AppDbContext>>();
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll(typeof(Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<AppDbContext>));
                    services.AddSingleton<IDbContextFactory<AppDbContext>>(new InMemoryDbContextFactory(dbOptions));
                    services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
                    foreach (var descriptor in services.Where(d => d.ImplementationType?.Name == "NewsSyncHostedService").ToList())
                    {
                        services.Remove(descriptor);
                    }
                    services.AddHttpClient(StandaloneB2CopyAuthClient.HttpClientName)
                        .ConfigurePrimaryHttpMessageHandler(() => handler);
                });
            });

            HttpClient client;
            var original = new Dictionary<string, string?>();
            foreach (var kv in envVars)
            {
                original[kv.Key] = Environment.GetEnvironmentVariable(kv.Key);
                Environment.SetEnvironmentVariable(kv.Key, kv.Value);
            }
            try
            {
                client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            }
            catch
            {
                foreach (var kv in original) Environment.SetEnvironmentVariable(kv.Key, kv.Value);
                internalEfProvider.Dispose();
                throw;
            }
            finally
            {
                foreach (var kv in original) Environment.SetEnvironmentVariable(kv.Key, kv.Value);
            }

            return Task.FromResult(new TestHost(factory, client, logs, factory.Services, internalEfProvider));
        }

        public HttpRequestMessage CreateRequest(HttpMethod method, string url, string userId, string role, string audience)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(userId, role, audience));
            return request;
        }

        public async Task SeedAccountAsync(string userId, Guid accountId, long? login, string? server, bool isActive, bool revoked = false, DateTime? lastHeartbeatUtc = null, bool terminalConnected = false)
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Mt5Accounts.Add(new Mt5Account
            {
                Id = accountId,
                UserId = userId,
                Nickname = "Test",
                ApiKeyHash = "hash",
                ApiKeyPrefix = "pref",
                AccountLogin = login,
                BrokerServer = server,
                AccountType = Mt5AccountType.Real,
                Currency = "USD",
                IsActive = isActive,
                TerminalConnected = terminalConnected,
                TradeAllowed = true,
                LastHeartbeatAtUtc = lastHeartbeatUtc,
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                RevokedAtUtc = revoked ? DateTime.UtcNow.AddMinutes(-1) : null,
            });
            await db.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
            await _internalEfProvider.DisposeAsync();
        }

        private static string CreateToken(string userId, string role, string audience)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                issuer: JwtIssuer,
                audience: JwtAudience,
                claims: new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Name, "Test User"),
                    new Claim(ClaimTypes.Role, role),
                    new Claim("audience", audience)
                },
                expires: DateTime.UtcNow.AddMinutes(30),
                signingCredentials: creds);
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;
        public List<CapturedRequest> Requests { get; } = new();
        public CapturingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            => _responder = req => Task.FromResult(responder(req));
        public CapturingHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
            => _responder = responder;

        public void Reset() => Requests.Clear();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var headers = request.Headers.ToDictionary(h => h.Key, h => h.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            if (request.Content != null)
            {
                foreach (var h in request.Content.Headers)
                    headers[h.Key] = h.Value.ToArray();
            }
            Requests.Add(new CapturedRequest(request.Method, request.RequestUri, body, headers));
            return await _responder(request);
        }
    }

    private sealed record CapturedRequest(HttpMethod Method, Uri? Uri, string? Body, Dictionary<string, string[]> Headers);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentLogSink Entries { get; } = new();
        public IReadOnlyList<LogEntry> Snapshot() => Entries.Snapshot();
        public ILogger CreateLogger(string categoryName) => new SinkLogger(Entries, categoryName);
        public void Dispose() { }
        private sealed class SinkLogger(ConcurrentLogSink sink, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => sink.Add(new LogEntry(logLevel, category, formatter(state, exception)));
        }
    }

    public sealed class ConcurrentLogSink
    {
        private readonly object _gate = new();
        private readonly List<LogEntry> _entries = new();
        public void Add(LogEntry entry) { lock (_gate) _entries.Add(entry); }
        public IReadOnlyList<LogEntry> Snapshot() { lock (_gate) return _entries.ToList(); }
    }

    public sealed record LogEntry(LogLevel Level, string Category, string Message);
}












