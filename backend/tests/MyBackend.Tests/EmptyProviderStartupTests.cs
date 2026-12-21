using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Dashboard;
using MyBackend.Modules.News;
using MyBackend.Modules.News.Application;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class EmptyProviderStartupTests : IAsyncLifetime
{
    private readonly string _databaseName = "empty-provider-tests-" + Guid.NewGuid();
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _configuration = null!;

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MetaQuotesProvider,
            ["Calendar:Ingest:ApiKey"] = "test-calendar-key",
            ["News:Provider"] = "Finnhub",
            ["News:Finnhub:ApiKey"] = ""
        };
        _configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddPlatformShared(_configuration);
        builder.Services.AddCalendarModule(_configuration);
        builder.Services.AddNewsModule(_configuration);
        builder.Services.AddDashboardModule();
        foreach (var descriptor in builder.Services
                     .Where(descriptor => descriptor.ImplementationType?.Name == "NewsSyncHostedService")
                     .ToList())
        {
            builder.Services.Remove(descriptor);
        }

        _app = builder.Build();
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        _app.UseRouting();
        _app.UseRateLimiter();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapDashboardModule();
        _app.MapCalendarModule();
        _app.MapNewsModule();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Dashboard_ticker_stays_up_with_empty_calendar_and_missing_finnhub_key()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/ticker");
        AddCustomerToken(request);

        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, body);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.True(root.GetProperty("newsAvailable").GetBoolean());
        Assert.True(root.GetProperty("calendarAvailable").GetBoolean());
        Assert.Empty(root.GetProperty("news").EnumerateArray());
        Assert.Empty(root.GetProperty("calendar").EnumerateArray());
    }

    [Fact]
    public async Task Calendar_with_empty_table_reports_empty_events_and_stale_status()
    {
        using (var request = new HttpRequestMessage(
                   HttpMethod.Get,
                   $"/api/calendar/events?from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).UtcDateTime.ToString("O"))}" +
                   $"&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).UtcDateTime.ToString("O"))}"))
        {
            AddCustomerToken(request);
            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Empty(document.RootElement.EnumerateArray());
        }

        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/calendar/status"))
        {
            AddCustomerToken(request);
            var response = await _client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("lastReceivedUtc").ValueKind);
            Assert.True(document.RootElement.GetProperty("stale").GetBoolean());
        }
    }

    [Fact]
    public async Task News_sync_with_empty_finnhub_key_completes_without_items_or_exceptions()
    {
        using var scope = _app.Services.CreateScope();
        var sync = scope.ServiceProvider.GetRequiredService<INewsSyncService>();

        var added = await sync.SyncAsync(CancellationToken.None);

        Assert.Equal(0, added);
    }

    private void AddCustomerToken(HttpRequestMessage request)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, "empty-provider-test"),
                new Claim(ClaimTypes.NameIdentifier, "empty-provider-test"),
                new Claim(ClaimTypes.Name, "Empty Provider Tester"),
                new Claim(ClaimTypes.Role, UserRoles.Customer),
                new Claim("audience", UserAudiences.Customer)
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));
    }
}
