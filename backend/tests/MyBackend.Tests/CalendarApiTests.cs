using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Modules.Calendar;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class CalendarApiTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _config = null!;

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MockProvider
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddCalendarModule(_config);

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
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
    public async Task Missing_token_returns_401()
    {
        var response = await _client.GetAsync(EventsUrl(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2)));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Non_customer_token_returns_403()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            EventsUrl(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2)));
        AddToken(request, "admin-1", "Ops User", UserRoles.Admin, UserAudiences.Admin);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reversed_range_returns_400()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            EventsUrl(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(-1)));
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Range_longer_than_14_days_returns_400()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            EventsUrl(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(20)));
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_impact_returns_400()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            EventsUrl(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2)) + "&impact=critical");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_time_zone_returns_400()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/calendar/days?from={Today()}&to={Today(1)}&tz=Mars/Olympus");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Customer_can_get_events_filtered_by_impact_and_currency()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            EventsUrl(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(10)) +
            "&impact=high&currency=USD&lang=en");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var events = document.RootElement.EnumerateArray().ToList();

        Assert.NotEmpty(events);
        Assert.All(events, item =>
        {
            Assert.Equal("high", item.GetProperty("impact").GetString());
            Assert.Equal("USD", item.GetProperty("currency").GetString());
            Assert.EndsWith("Z", item.GetProperty("startsAtUtc").GetString());
            Assert.True(item.GetProperty("title").TryGetProperty("en", out _));
            Assert.True(item.GetProperty("title").TryGetProperty("es", out _));
        });
    }

    [Fact]
    public async Task Customer_can_get_daily_counts_for_a_time_zone()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/calendar/days?from={Today()}&to={Today(13)}&tz=UTC");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var days = document.RootElement.EnumerateArray().ToList();

        Assert.Equal(14, days.Count);
        Assert.All(days, day =>
        {
            Assert.True(day.TryGetProperty("high", out _));
            Assert.True(day.TryGetProperty("medium", out _));
            Assert.True(day.TryGetProperty("low", out _));
        });
    }

    [Fact]
    public async Task Next_high_impact_returns_a_high_impact_event()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/next-high-impact");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        Assert.Equal("high", document.RootElement.GetProperty("impact").GetString());
    }

    private static string EventsUrl(DateTimeOffset from, DateTimeOffset to) =>
        $"/api/calendar/events?from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&to={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}";

    private static string Today(int addDays = 0) =>
        DateTime.UtcNow.Date.AddDays(addDays).ToString("yyyy-MM-dd");

    private void AddCustomerToken(HttpRequestMessage request) =>
        AddToken(request, "user-1", "Jordan Avery", UserRoles.Customer, UserAudiences.Customer);

    private void AddToken(HttpRequestMessage request, string id, string name, string role, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, id),
                new Claim(ClaimTypes.NameIdentifier, id),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience)
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);
    }
}
