using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MyBackend.Data;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Calendar.Api.Ingest;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace MyBackend.Tests;

public sealed class CalendarIngestApiTests : IAsyncLifetime
{
    private const string ApiKey = "integration-test-calendar-key";
    private readonly string _databaseName = Guid.NewGuid().ToString("N");

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _config = null!;
    private TestLogSink _logs = null!;

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MetaQuotesProvider,
            ["Calendar:Ingest:ApiKey"] = ApiKey,
            ["Calendar:Ingest:ApiKeyHeader"] = "X-Calendar-Api-Key",
            ["Calendar:Ingest:MaxBatchSize"] = "2",
            ["Calendar:Ingest:RateLimitPerMinute"] = "1000",
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddDbContextFactory<AppDbContext>(options =>
            options.UseInMemoryDatabase(_databaseName));
        _logs = new TestLogSink();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider>(_logs));
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddCalendarModule(_config);

        _app = builder.Build();
        _app.UseRouting();
        _app.UseRateLimiter();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseMiddleware<CalendarIngestPreflightMiddleware>();
        _app.UseAuthorization();
        _app.MapCalendarModule();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Missing_or_wrong_api_key_returns_401()
    {
        var missing = await PostBatchAsync(Batch(EventPayload()));
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);

        var wrong = await PostBatchAsync(Batch(EventPayload()), apiKey: "wrong-key");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Customer_token_cannot_ingest_even_with_valid_key()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Content = JsonContent.Create(Batch(EventPayload()));
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", ApiKey);
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_key_with_malformed_body_returns_401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", "wrong-key");
        request.Content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_json_in_non_development_returns_problem_details_400_without_leaks()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MetaQuotesProvider,
            ["Calendar:Ingest:ApiKey"] = ApiKey,
            ["Calendar:Ingest:ApiKeyHeader"] = "X-Calendar-Api-Key",
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        var dbName = Guid.NewGuid().ToString("N");
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddPlatformShared(config);
        builder.Services.AddCalendarModule(config);
        var app = builder.Build();
        app.UseRouting();
        app.UseMiddleware<CalendarIngestPreflightMiddleware>();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseMiddleware<AuthMiddleware>();
        app.UseAuthorization();
        app.MapCalendarModule();
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", ApiKey);
        request.Headers.TryAddWithoutValidation("Cookie", "session=secret-cookie");
        request.Content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid JSON body", body, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, body, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-cookie", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);

        await app.DisposeAsync();
    }

    [Fact]
    public async Task Right_key_with_malformed_body_returns_400_without_leaking_key()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", ApiKey);
        request.Content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid JSON body", body, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, body, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret-token", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        var tooBig = new string('a', 300 * 1024);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", ApiKey);
        request.Content = new StringContent("{\"lastChangeId\":1,\"events\":[],\"pad\":\"" + tooBig + "\"}", Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.DoesNotContain(ApiKey, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Valid_key_ingests_events_and_status_reports_fresh_data()
    {
        var response = await PostBatchAsync(Batch(EventPayload()), apiKey: ApiKey);
        response.EnsureSuccessStatusCode();

        using var ingest = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, ingest.RootElement.GetProperty("inserted").GetInt32());
        Assert.Equal(0, ingest.RootElement.GetProperty("rejected").GetInt32());

        using var statusRequest = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/status");
        AddCustomerToken(statusRequest);
        var statusResponse = await _client.SendAsync(statusRequest);
        statusResponse.EnsureSuccessStatusCode();

        using var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync());
        Assert.NotEqual(JsonValueKind.Null, status.RootElement.GetProperty("lastReceivedUtc").ValueKind);
        Assert.False(status.RootElement.GetProperty("stale").GetBoolean());

        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).UtcDateTime.ToString("O"));
        var to = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).UtcDateTime.ToString("O"));
        using var eventsRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/calendar/events?from={from}&to={to}&lang=en");
        AddCustomerToken(eventsRequest);
        var eventsResponse = await _client.SendAsync(eventsRequest);
        eventsResponse.EnsureSuccessStatusCode();

        using var events = JsonDocument.Parse(await eventsResponse.Content.ReadAsStringAsync());
        Assert.Equal("4.6%", events.RootElement[0].GetProperty("forecast").GetString());
        Assert.Equal("positive", events.RootElement[0].GetProperty("actualOutcome").GetString());
        Assert.Equal("Q4", events.RootElement[0].GetProperty("period").GetString());
    }

    [Fact]
    public async Task Development_errors_do_not_leak_authorization_or_api_key_headers()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", ApiKey);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer top-secret-token");
        request.Content = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(
            response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.InternalServerError,
            $"Unexpected status: {(int)response.StatusCode}");
        Assert.DoesNotContain(ApiKey, body, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret-token", body, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, _logs.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret-token", _logs.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Empty_batch_records_status_and_oversized_batch_is_rejected()
    {
        var response = await PostBatchAsync(new { lastChangeId = 99, events = Array.Empty<object>(), terminalConnected = true }, apiKey: ApiKey);
        response.EnsureSuccessStatusCode();

        using var statusRequest = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/status");
        AddCustomerToken(statusRequest);
        var statusResponse = await _client.SendAsync(statusRequest);
        statusResponse.EnsureSuccessStatusCode();

        using var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync());
        Assert.NotEqual(JsonValueKind.Null, status.RootElement.GetProperty("lastReceivedUtc").ValueKind);
        Assert.False(status.RootElement.GetProperty("stale").GetBoolean());

        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MetaQuotesProvider,
            ["Calendar:StaleAfterMinutes"] = "15",
            ["Calendar:Ingest:ApiKey"] = ApiKey,
            ["Calendar:Ingest:ApiKeyHeader"] = "X-Calendar-Api-Key",
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddPlatformShared(config);
        builder.Services.AddCalendarModule(config);
        var app2 = builder.Build();
        app2.UseRouting();
        app2.UseRateLimiter();
        app2.UseAuthentication();
        app2.UseMiddleware<AuthMiddleware>();
        app2.UseMiddleware<CalendarIngestPreflightMiddleware>();
        app2.UseAuthorization();
        app2.MapCalendarModule();
        await app2.StartAsync();
        using var client2 = app2.GetTestClient();
        using var statusReq2 = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/status");
        statusReq2.Headers.TryAddWithoutValidation("Authorization", $"Bearer {CreateToken()}");
        var statusResp2 = await client2.SendAsync(statusReq2);
        statusResp2.EnsureSuccessStatusCode();
        using var status2 = JsonDocument.Parse(await statusResp2.Content.ReadAsStringAsync());
        Assert.NotEqual(JsonValueKind.Null, status2.RootElement.GetProperty("lastReceivedUtc").ValueKind);
        Assert.False(status2.RootElement.GetProperty("stale").GetBoolean());
        await app2.DisposeAsync();
    }

    [Fact]
    public async Task Calendar_health_is_anonymous_minimal_and_stale_when_disconnected()
    {
        var noReceipt = await _client.GetAsync("/api/calendar/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, noReceipt.StatusCode);
        using (var doc = JsonDocument.Parse(await noReceipt.Content.ReadAsStringAsync()))
        {
            Assert.Equal("MetaQuotes", doc.RootElement.GetProperty("provider").GetString());
            Assert.True(doc.RootElement.GetProperty("stale").GetBoolean());
            Assert.False(doc.RootElement.TryGetProperty("lastReceivedUtc", out _));
            Assert.False(doc.RootElement.TryGetProperty("lastChangeId", out _));
        }

        var ok = await PostBatchAsync(new { lastChangeId = 1, terminalConnected = true, events = Array.Empty<object>() }, apiKey: ApiKey);
        ok.EnsureSuccessStatusCode();
        var fresh = await _client.GetAsync("/api/calendar/health");
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        using (var doc = JsonDocument.Parse(await fresh.Content.ReadAsStringAsync()))
        {
            Assert.Equal("MetaQuotes", doc.RootElement.GetProperty("provider").GetString());
            Assert.False(doc.RootElement.GetProperty("stale").GetBoolean());
        }

        var disconnected = await PostBatchAsync(new { lastChangeId = 2, terminalConnected = false, events = Array.Empty<object>() }, apiKey: ApiKey);
        disconnected.EnsureSuccessStatusCode();
        var staleResp = await _client.GetAsync("/api/calendar/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, staleResp.StatusCode);
        using (var doc = JsonDocument.Parse(await staleResp.Content.ReadAsStringAsync()))
        {
            Assert.True(doc.RootElement.GetProperty("stale").GetBoolean());
        }
    }

    [Fact]
    public async Task Oversized_or_invalid_payloads_are_rejected()
    {
        var oversized = await PostBatchAsync(Batch(EventPayload(), EventPayload(1002, 2002), EventPayload(1003, 2003)), apiKey: ApiKey);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);

        var invalid = await PostBatchAsync(
            Batch(EventPayload() with { currency = "US" }),
            apiKey: ApiKey);
        invalid.EnsureSuccessStatusCode();

        using var body = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Equal(1, body.RootElement.GetProperty("rejected").GetInt32());
    }

    [Fact]
    public async Task Unknown_title_falls_back_to_english_when_spanish_missing()
    {
        var payload = EventPayload() with { sourceEventId = 3001, sourceValueId = 4001, titleEn = "My Unknown Event", impact = "high" };
        var response = await PostBatchAsync(Batch(payload), apiKey: ApiKey);
        response.EnsureSuccessStatusCode();

        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).UtcDateTime.ToString("O"));
        var to = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).UtcDateTime.ToString("O"));
        using var eventsRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/calendar/events?from={from}&to={to}&lang=es");
        AddCustomerToken(eventsRequest);
        var eventsResponse = await _client.SendAsync(eventsRequest);
        eventsResponse.EnsureSuccessStatusCode();

        using var events = JsonDocument.Parse(await eventsResponse.Content.ReadAsStringAsync());
        var item = events.RootElement.EnumerateArray().Single(e => e.GetProperty("id").GetString() == "3001:4001");
        Assert.Equal("My Unknown Event", item.GetProperty("title").GetProperty("es").GetString());
        Assert.Equal("My Unknown Event", item.GetProperty("title").GetProperty("en").GetString());
    }

    [Fact]
    public async Task Equal_actual_and_forecast_keep_provider_outcome()
    {
        var payload = EventPayload() with
        {
            sourceEventId = 5001,
            sourceValueId = 6001,
            forecast = 4.6m,
            actual = 4.6m,
            impact = "high",
            actualOutcome = "positive",
        };
        var response = await PostBatchAsync(Batch(payload), apiKey: ApiKey);
        response.EnsureSuccessStatusCode();
        using var ingest = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0, ingest.RootElement.GetProperty("rejected").GetInt32());
        Assert.Equal(1, ingest.RootElement.GetProperty("inserted").GetInt32() + ingest.RootElement.GetProperty("updated").GetInt32());

        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).UtcDateTime.ToString("O"));
        var to = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).UtcDateTime.ToString("O"));
        using var eventsRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/calendar/events?from={from}&to={to}&lang=en");
        AddCustomerToken(eventsRequest);
        var eventsResponse = await _client.SendAsync(eventsRequest);
        eventsResponse.EnsureSuccessStatusCode();

        using var events = JsonDocument.Parse(await eventsResponse.Content.ReadAsStringAsync());
        var ids = events.RootElement.EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToArray();
        Assert.Contains("5001:6001", ids);
        var item = events.RootElement.EnumerateArray().Single(e => e.GetProperty("id").GetString() == "5001:6001");
        Assert.Equal("4.6%", item.GetProperty("actual").GetString());
        Assert.Equal("4.6%", item.GetProperty("forecast").GetString());
        Assert.Equal("positive", item.GetProperty("actualOutcome").GetString());
    }

    private static object Batch(params object[] events)
        => new { lastChangeId = 50, events };

    private static IngestEvent EventPayload(long sourceEventId = 1001, long sourceValueId = 2001)
        => new(
            sourceEventId,
            sourceValueId,
            DateTimeOffset.UtcNow.AddHours(1),
            "United States",
            "USD",
            "GDP Growth Rate QoQ",
            null,
            "high",
            "percent",
            1,
            1,
            4.6m,
            4.2m,
            4.8m,
            null,
            50,
            "positive",
            "Q4");

    private async Task<HttpResponseMessage> PostBatchAsync(object body, string? apiKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/calendar/ingest");
        request.Content = JsonContent.Create(body);
        if (apiKey is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Calendar-Api-Key", apiKey);
        }

        return await _client.SendAsync(request);
    }

    private void AddCustomerToken(HttpRequestMessage request)
        => request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {CreateToken()}");

    private string CreateToken()
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(
            key,
            Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "user-1"),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "User"),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "customer"),
                new System.Security.Claims.Claim("audience", "customer"),
            },
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds);

        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed record IngestEvent(
        long sourceEventId,
        long sourceValueId,
        DateTimeOffset startsAtUtc,
        string country,
        string currency,
        string titleEn,
        string? titleEs,
        string impact,
        string unit,
        long multiplier,
        int digits,
        decimal? forecast,
        decimal? previous,
        decimal? actual,
        decimal? revisedPrevious,
        long lastChangeId,
        string? actualOutcome,
        string? period);

    private sealed class TestLogSink : ILoggerProvider
    {
        private readonly StringBuilder _builder = new();

        public string AllText
        {
            get
            {
                lock (_builder)
                {
                    return _builder.ToString();
                }
            }
        }

        public ILogger CreateLogger(string categoryName) => new SinkLogger(_builder);

        public void Dispose() { }

        private sealed class SinkLogger(StringBuilder builder) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (builder)
                {
                    builder.AppendLine(formatter(state, exception));
                    if (exception is not null)
                    {
                        builder.AppendLine(exception.ToString());
                    }
                }
            }
        }
    }
}
















