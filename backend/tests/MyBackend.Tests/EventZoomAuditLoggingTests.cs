using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Shared.Audit;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventZoomAuditLoggingTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task AdminZoomCreateUpdateDelete_RecordSafeAuditEntries()
    {
        var auditLog = new InMemoryAuditLog(new FixedTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)));
        var zoomService = new StubEventsZoomService();
        await using var host = await AuditTestHost.StartAsync(zoomService, auditLog);
        var path = $"/api/admin/events/{EventId}/sessions/{SessionId}/zoom";

        Assert.Equal(HttpStatusCode.OK, (await SendAdminAsync(host, HttpMethod.Post, path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAdminAsync(host, HttpMethod.Put, path)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAdminAsync(host, HttpMethod.Delete, path)).StatusCode);

        var entries = auditLog.Snapshot();
        Assert.Equal(3, entries.Count);
        Assert.Equal(["events.zoom.create", "events.zoom.update", "events.zoom.delete"], entries.Select(e => e.Action).ToArray());

        foreach (var entry in entries)
        {
            Assert.Equal("admin-42", entry.ActorUserId);
            Assert.Equal($"event:{EventId}/session:{SessionId}/zoom", entry.Target);
            Assert.Equal("succeeded", entry.Metadata["outcome"]);
            Assert.Equal(EventId.ToString(), entry.Metadata["eventId"]);
            Assert.Equal(SessionId.ToString(), entry.Metadata["sessionId"]);
            Assert.DoesNotContain(entry.Metadata.Keys, k =>
                k.Contains("url", StringComparison.OrdinalIgnoreCase)
                || k.Contains("password", StringComparison.OrdinalIgnoreCase)
                || k.Contains("secret", StringComparison.OrdinalIgnoreCase)
                || k.Contains("token", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task AdminZoomFailure_RecordsFailedAuditEntry_WithoutSensitiveDetails()
    {
        var auditLog = new InMemoryAuditLog(new FixedTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)));
        var zoomService = new StubEventsZoomService
        {
            ExceptionToThrow = new EventZoomRemoteException("Zoom authentication failed.", HttpStatusCode.BadGateway, "zoom_auth_failed")
        };
        await using var host = await AuditTestHost.StartAsync(zoomService, auditLog);
        var path = $"/api/admin/events/{EventId}/sessions/{SessionId}/zoom";

        var response = await SendAdminAsync(host, HttpMethod.Post, path);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);

        var entry = Assert.Single(auditLog.Snapshot());
        Assert.Equal("admin-42", entry.ActorUserId);
        Assert.Equal("events.zoom.create", entry.Action);
        Assert.Equal("failed", entry.Metadata["outcome"]);
        Assert.Equal("EventZoomRemoteException", entry.Metadata["errorType"]);
        Assert.Equal("zoom_auth_failed", entry.Metadata["errorCode"]);
    }

    private static Task<HttpResponseMessage> SendAdminAsync(AuditTestHost host, HttpMethod method, string path)
    {
        var req = new HttpRequestMessage(method, path);
        host.AddAdminToken(req, "admin-42");
        return host.Client.SendAsync(req);
    }

    private sealed class AuditTestHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly IConfiguration _config;

        private AuditTestHost(WebApplication app, HttpClient client, IConfiguration config)
        {
            _app = app;
            Client = client;
            _config = config;
        }

        public HttpClient Client { get; }

        public static async Task<AuditTestHost> StartAsync(IEventsZoomService zoomService, IAuditLog auditLog)
        {
            var settings = new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "TradingClub",
                ["Jwt:Audience"] = "TradingClubWeb",
                ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456"
            };
            var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(settings);
            builder.Services.AddLogging();
            builder.Services.AddRouting();
            builder.Services.AddAudienceAuthorization(config);
            builder.Services.AddScoped<CurrentUser>();
            builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());
            builder.Services.AddSingleton<IAuditLog>(auditLog);
            builder.Services.AddSingleton(zoomService);
            builder.Services.AddSingleton<IEventsService>(new NoOpAdminEventsService());

            var app = builder.Build();
            app.UseRouting();
            app.UseAuthentication();
            app.UseMiddleware<AuthMiddleware>();
            app.UseAuthorization();
            app.MapAdminEventsApi();
            await app.StartAsync();
            return new AuditTestHost(app, app.GetTestClient(), config);
        }

        public void AddAdminToken(HttpRequestMessage request, string userId)
        {
            var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
            var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
            var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims:
                [
                    new Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, userId),
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Role, UserRoles.Admin),
                    new Claim("audience", UserAudiences.Admin)
                ],
                expires: DateTime.UtcNow.AddHours(1),
                signingCredentials: creds);
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token));
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.DisposeAsync();
        }
    }

    private sealed class NoOpAdminEventsService : IEventsService
    {
        public Task<MyBackend.Modules.Events.Api.Customer.PagedResponseDto<MyBackend.Modules.Events.Api.Customer.EventListItemDto>> ListEventsAsync(MyBackend.Modules.Events.Api.Customer.EventListQuery query, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Customer.EventDetailDto> GetEventAsync(string slug, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Customer.EventRegistrationResponseDto> RegisterAsync(Guid eventId, MyBackend.Modules.Events.Api.Customer.RegisterForEventRequest request, string currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Customer.EventRegistrationResponseDto> CancelRegistrationAsync(Guid eventId, string currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminPagedResponseDto<AdminEventListItemDto>> ListAdminEventsAsync(AdminEventListQuery query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> CreateEventAsync(CreateEventRequest request, string adminUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> GetAdminEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> UpdateEventAsync(Guid eventId, UpdateEventRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> PublishEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> CancelEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventDetailDto> CompleteEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventSessionDto> AddSessionAsync(Guid eventId, UpsertEventSessionRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyList<AdminEventSessionDto>> BulkAddSessionsAsync(Guid eventId, BulkCreateEventSessionsRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminEventSessionDto> UpdateSessionAsync(Guid eventId, Guid sessionId, UpsertEventSessionRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminPagedResponseDto<AdminRegistrantDto>> ListRegistrationsAsync(Guid eventId, AdminRegistrationsQuery query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AdminRegistrantDto> UpdateAttendanceAsync(Guid eventId, Guid registrationId, UpdateAttendanceRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
