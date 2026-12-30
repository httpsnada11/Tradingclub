using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Models;
using MyBackend.Modules.Broker.Contracts;
using MyBackend.Modules.FirstSteps;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class FirstStepsTests : IAsyncLifetime
{
    private sealed class StubBrokerAccountQuery : IBrokerAccountQuery
    {
        public ActiveBrokerSummary? Current { get; set; }

        public Task<ActiveBrokerSummary?> GetActiveForUserAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(Current);
    }

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _config = null!;
    private readonly StubBrokerAccountQuery _brokerStub = new();

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        var dbName = "first-steps-tests-" + Guid.NewGuid();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddSingleton<IBrokerAccountQuery>(_brokerStub);
        builder.Services.AddFirstStepsModule();

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapFirstStepsModule();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task AuthBoundaries_RejectUnauthenticatedAndAdmin()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/first-steps")).StatusCode);

        using var adminReq = new HttpRequestMessage(HttpMethod.Get, "/api/first-steps");
        AddToken(adminReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(adminReq)).StatusCode);
    }

    [Fact]
    public async Task EndToEnd_OnboardingJourney_ProgressesFromZeroTo100Percent()
    {
        const string userId = "cust-journey-1";

        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Id = userId,
                FullName = "Journey Trader",
                Email = "journey@test.local",
                Role = "customer",
                IsEmailVerified = false,
            });
            await db.SaveChangesAsync();
        }

        // Stage 1: Fresh account -> 0 / 6 (0%)
        var s0 = await GetSummaryAsync(userId);
        Assert.Equal(0, s0.GetProperty("completedCount").GetInt32());
        Assert.Equal(6, s0.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, s0.GetProperty("progressPercent").GetInt32());

        // Auto-tracked steps cannot be spoofed manually -> 400
        using var spoofReq = new HttpRequestMessage(HttpMethod.Post, "/api/first-steps/steps/connect_mt5/acknowledge");
        AddToken(spoofReq, userId, UserRoles.Customer, UserAudiences.Customer);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(spoofReq)).StatusCode);

        // Unknown step -> 404
        using var missingReq = new HttpRequestMessage(HttpMethod.Post, "/api/first-steps/steps/does_not_exist/acknowledge");
        AddToken(missingReq, userId, UserRoles.Customer, UserAudiences.Customer);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(missingReq)).StatusCode);

        // Stage 2: Email verified -> 1 / 6 (17%)
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FirstAsync(u => u.Id == userId);
            user.IsEmailVerified = true;
            await db.SaveChangesAsync();
        }
        Assert.Equal(17, (await GetSummaryAsync(userId)).GetProperty("progressPercent").GetInt32());

        // Stage 2b: Generated MT5 key only (#Pending, no login/heartbeat yet) -> connect_mt5 stays false (17%)
        _brokerStub.Current = new ActiveBrokerSummary(
            Guid.NewGuid(),
            null,
            null,
            "Demo",
            "Offline",
            false,
            0m,
            0m,
            "USD",
            null);
        Assert.Equal(17, (await GetSummaryAsync(userId)).GetProperty("progressPercent").GetInt32());

        // Stage 3: MT5 paired (Offline) -> 2 / 6 (33%)
        _brokerStub.Current = new ActiveBrokerSummary(
            Guid.NewGuid(),
            5060772804,
            "MetaQuotes-Demo",
            "Demo",
            "Offline",
            false,
            100000m,
            100000m,
            "USD",
            DateTime.UtcNow);
        Assert.Equal(33, (await GetSummaryAsync(userId)).GetProperty("progressPercent").GetInt32());

        // Stage 4: MT5 live Running -> 3 / 6 (50%)
        _brokerStub.Current = _brokerStub.Current with { ConnectionStatus = "Running", TradeAllowed = true };
        Assert.Equal(50, (await GetSummaryAsync(userId)).GetProperty("progressPercent").GetInt32());

        // Stage 5: Acknowledge the 3 manual steps (with idempotent duplicate ack) -> 6 / 6 (100%)
        await AcknowledgeAsync(userId, "review_calendar");
        await AcknowledgeAsync(userId, "review_calendar");
        await AcknowledgeAsync(userId, "review_journal_rules");
        var finalSummary = await AcknowledgeAsync(userId, "explore_strategies");

        Assert.Equal(6, finalSummary.GetProperty("completedCount").GetInt32());
        Assert.Equal(100, finalSummary.GetProperty("progressPercent").GetInt32());
    }

    private async Task<JsonElement> GetSummaryAsync(string userId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/first-steps");
        AddToken(req, userId, UserRoles.Customer, UserAudiences.Customer);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private async Task<JsonElement> AcknowledgeAsync(string userId, string stepId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/first-steps/steps/{stepId}/acknowledge");
        AddToken(req, userId, UserRoles.Customer, UserAudiences.Customer);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private void AddToken(HttpRequestMessage request, string id, string role, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, id),
                new Claim(ClaimTypes.Name, "Test User"),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience),
            ],
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds);

        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));
    }
}
