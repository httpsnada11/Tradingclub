using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using MyBackend.Modules.Dashboard;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class ApiAuthorizationTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddPlatformShared();
        builder.Services.AddDashboardModule();

        _app = builder.Build();
        _app.UseRouting();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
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

    private static void AddToken(
        HttpRequestMessage request,
        string id,
        string name,
        string role,
        string audience)
    {
        request.Headers.Add("X-User-Id", id);
        request.Headers.Add("X-User-Name", name);
        request.Headers.Add("X-User-Role", role);
        request.Headers.Add("X-User-Audience", audience);
    }
}
