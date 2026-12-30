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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Modules;
using MyBackend.Modules.Academy;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Dashboard;
using MyBackend.Modules.Events;
using MyBackend.Modules.FirstSteps;
using MyBackend.Modules.Journal;
using MyBackend.Modules.News;
using MyBackend.Modules.StrategiesScanners;
using MyBackend.Shared;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class ApiAuthorizationTests : IAsyncLifetime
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
            ["Calendar:Provider"] = CalendarOptions.MockProvider,
            ["News:Provider"] = "Mock"
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        var dbName = "auth-tests-" + Guid.NewGuid();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddCalendarModule(_config);
        builder.Services.AddNewsModule(_config);
        builder.Services.AddDashboardModule();
        builder.Services.AddSingleton(new ModuleRegistry(
            new[]
            {
                DashboardModule.Manifest,
                FirstStepsModule.Manifest,
                JournalModule.Manifest,
                CalendarModule.Manifest,
                AiAgentModule.Manifest,
                EventsModule.Manifest,
                NewsModule.Manifest,
                AcademyModule.Manifest,
                StrategiesScannersModule.Manifest,
            }
                .Concat(ScaffoldModuleCatalog.Manifests)));

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapModuleCatalog();
        _app.MapDashboardModule();
        _app.MapGroup("/api/admin/dashboard")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .MapGet("/probe", () => Results.Ok(new { ok = true }));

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
        var response = await _client.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_token_gets_403_on_customer_routes()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/summary");
        AddToken(request, "admin-1", "Ops User", UserRoles.Admin, UserAudiences.Admin);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Customer_token_gets_403_on_admin_routes()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/probe");
        AddToken(request, "user-1", "Jordan Avery", UserRoles.Customer, UserAudiences.Customer);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Customer_token_can_call_customer_routes()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/summary");
        AddToken(request, "user-1", "Jordan Avery", UserRoles.Customer, UserAudiences.Customer);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Admin_token_can_call_admin_routes()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/probe");
        AddToken(request, "admin-1", "Ops User", UserRoles.Admin, UserAudiences.Admin);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Admin_role_with_customer_audience_is_rejected_from_admin_routes()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/probe");
        AddToken(request, "admin-1", "Ops User", UserRoles.Admin, UserAudiences.Customer);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Module_catalog_requires_a_customer_token()
    {
        var response = await _client.GetAsync("/api/modules");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_token_gets_403_on_module_catalog()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/modules");
        AddToken(request, "admin-1", "Ops User", UserRoles.Admin, UserAudiences.Admin);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Module_catalog_returns_available_and_locked_modules()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/modules");
        AddToken(request, "user-1", "Jordan Avery", UserRoles.Customer, UserAudiences.Customer);
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var modules = document.RootElement.EnumerateArray().ToList();

        Assert.Equal(22, modules.Count);
        Assert.Contains(modules, module =>
            module.GetProperty("id").GetString() == "dashboard" &&
            module.GetProperty("state").GetString() == ModuleAccessState.Available);

        var telegram = Assert.Single(modules, module => module.GetProperty("id").GetString() == "telegram-access");
        Assert.Equal(ModuleAccessState.Locked, telegram.GetProperty("state").GetString());
        Assert.Equal(ModuleLockReason.UpgradeRequired, telegram.GetProperty("reason").GetString());
    }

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
