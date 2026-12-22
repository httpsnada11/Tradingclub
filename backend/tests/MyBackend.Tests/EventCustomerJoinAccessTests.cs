using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyBackend.Modules.Events;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventCustomerJoinAccessTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionAId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SessionBId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void RegisteredCustomer_OnPublishedEvent_ReceivesSafeJoinUrls_AndNoZoomId()
    {
        var details = CreateDetails(EventStatus.Published);
        var reg = CreateRegistration(EventRegistrationStatus.Registered, sessionId: null);

        var detailDto = details.ToDto(reg, registeredCount: 1);
        var listDto = new EventListItem(details.Event, 1, 9, reg).ToDto();

        Assert.Equal("https://zoom.us/j/1000", listDto.MeetingUrl);
        Assert.Equal("https://zoom.us/j/1000", detailDto.MeetingUrl);
        Assert.Null(detailDto.ZoomMeetingId);
        Assert.Equal("https://zoom.us/j/1001", detailDto.Sessions[0].JoinUrl);
        Assert.Equal("https://zoom.us/j/1002", detailDto.Sessions[1].JoinUrl);
    }

    [Fact]
    public void UnregisteredCustomer_ReceivesNoJoinUrls_AndNoZoomId()
    {
        var details = CreateDetails(EventStatus.Published);

        var detailDto = details.ToDto(myRegistration: null, registeredCount: 1);
        var listDto = new EventListItem(details.Event, 1, 9, CurrentUserRegistration: null).ToDto();

        Assert.Null(listDto.MeetingUrl);
        Assert.Null(detailDto.MeetingUrl);
        Assert.Null(detailDto.ZoomMeetingId);
        Assert.All(detailDto.Sessions, s => Assert.Null(s.JoinUrl));
    }

    [Fact]
    public void CancelledRegistration_ReceivesNoJoinUrls()
    {
        var details = CreateDetails(EventStatus.Published);
        var reg = CreateRegistration(EventRegistrationStatus.Cancelled, sessionId: SessionAId);

        var detailDto = details.ToDto(reg, registeredCount: 0);
        var listDto = new EventListItem(details.Event, 0, 10, reg).ToDto();

        Assert.Null(listDto.MeetingUrl);
        Assert.Null(detailDto.MeetingUrl);
        Assert.Null(detailDto.ZoomMeetingId);
        Assert.All(detailDto.Sessions, s => Assert.Null(s.JoinUrl));
    }

    [Fact]
    public void CancelledEvent_EvenWithRegisteredRow_ReceivesNoJoinUrls()
    {
        var details = CreateDetails(EventStatus.Cancelled);
        var reg = CreateRegistration(EventRegistrationStatus.Registered, sessionId: SessionAId);

        var detailDto = details.ToDto(reg, registeredCount: 1);
        var listDto = new EventListItem(details.Event, 1, 9, reg).ToDto();

        Assert.Null(listDto.MeetingUrl);
        Assert.Null(detailDto.MeetingUrl);
        Assert.Null(detailDto.ZoomMeetingId);
        Assert.All(detailDto.Sessions, s => Assert.Null(s.JoinUrl));
    }

    [Fact]
    public void MultiSession_SessionRegistration_ReceivesOnlyAssignedSessionJoinUrl()
    {
        var details = CreateDetails(EventStatus.Published);
        var reg = CreateRegistration(EventRegistrationStatus.Registered, sessionId: SessionAId);

        var detailDto = details.ToDto(reg, registeredCount: 1);

        Assert.Equal("https://zoom.us/j/1001", detailDto.Sessions.Single(s => s.Id == SessionAId).JoinUrl);
        Assert.Null(detailDto.Sessions.Single(s => s.Id == SessionBId).JoinUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://zoom.us/j/1001")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not-a-valid-url")]
    [InlineData("https://zoom.us/s/1001?zak=secret")]
    public void RegisteredCustomer_UnsafeOrMissingJoinUrl_ReturnsNull(string? unsafeUrl)
    {
        var details = CreateDetails(EventStatus.Published, sessionAUrl: unsafeUrl, meetingUrl: unsafeUrl);
        var reg = CreateRegistration(EventRegistrationStatus.Registered, sessionId: SessionAId);

        var detailDto = details.ToDto(reg, registeredCount: 1);

        Assert.Null(detailDto.MeetingUrl);
        Assert.Null(detailDto.Sessions.Single(s => s.Id == SessionAId).JoinUrl);
    }

    [Fact]
    public void CustomerDto_NeverExposesHostCredentials()
    {
        var details = CreateDetails(EventStatus.Published);
        var reg = CreateRegistration(EventRegistrationStatus.Registered, sessionId: null);
        var json = JsonSerializer.Serialize(details.ToDto(reg, 1));

        Assert.DoesNotContain("startUrl", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("start_url", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("encryptedPassword", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("zak=", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CustomerEndpoints_RejectAnonymousAndAdminRequests()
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
        builder.Services.AddSingleton<IEventsService>(new NoOpEventsService());

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseMiddleware<AuthMiddleware>();
        app.UseAuthorization();
        app.MapCustomerEventsApi();
        await app.StartAsync();

        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/events")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/events/sample-event")).StatusCode);

        using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/events/sample-event");
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims:
            [
                new Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, "admin-1"),
                new Claim(ClaimTypes.Role, UserRoles.Admin),
                new Claim("audience", UserAudiences.Admin)
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        adminRequest.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(adminRequest)).StatusCode);
    }

    private static EventDetails CreateDetails(
        EventStatus status,
        string? meetingUrl = "https://zoom.us/j/1000",
        string? sessionAUrl = "https://zoom.us/j/1001")
    {
        var now = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
        var evt = new EventRecordModel(
            EventId,
            "sample-event",
            "Sample Event",
            "Desc",
            EventType.Webinar,
            status,
            EventDeliveryMode.Online,
            now,
            now.AddHours(3),
            "UTC",
            null,
            meetingUrl,
            10,
            false,
            "987654321",
            "admin-1",
            now.AddDays(-1),
            now.AddDays(-1));

        var sessions = new[]
        {
            new EventSession(SessionAId, EventId, "Session A", now, now.AddHours(1), "Host A", sessionAUrl, 1),
            new EventSession(SessionBId, EventId, "Session B", now.AddHours(1), now.AddHours(2), "Host B", "https://zoom.us/j/1002", 2)
        };
        return new EventDetails(evt, sessions);
    }

    private static EventRegistrationModel CreateRegistration(EventRegistrationStatus status, Guid? sessionId)
    {
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        return new EventRegistrationModel(
            Guid.NewGuid(),
            EventId,
            sessionId,
            "customer-1",
            status,
            EventAttendanceStatus.Pending,
            null,
            "web",
            now,
            status == EventRegistrationStatus.Cancelled ? now.AddMinutes(5) : null);
    }

    private sealed class NoOpEventsService : IEventsService
    {
        public Task<PagedResponseDto<EventListItemDto>> ListEventsAsync(EventListQuery query, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventDetailDto> GetEventAsync(string slug, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationResponseDto> RegisterAsync(Guid eventId, RegisterForEventRequest request, string currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationResponseDto> CancelRegistrationAsync(Guid eventId, string currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminPagedResponseDto<MyBackend.Modules.Events.Api.Admin.AdminEventListItemDto>> ListAdminEventsAsync(MyBackend.Modules.Events.Api.Admin.AdminEventListQuery query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> CreateEventAsync(MyBackend.Modules.Events.Api.Admin.CreateEventRequest request, string adminUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> GetAdminEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> UpdateEventAsync(Guid eventId, MyBackend.Modules.Events.Api.Admin.UpdateEventRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> PublishEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> CancelEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventDetailDto> CompleteEventAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventSessionDto> AddSessionAsync(Guid eventId, MyBackend.Modules.Events.Api.Admin.UpsertEventSessionRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyList<MyBackend.Modules.Events.Api.Admin.AdminEventSessionDto>> BulkAddSessionsAsync(Guid eventId, MyBackend.Modules.Events.Api.Admin.BulkCreateEventSessionsRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminEventSessionDto> UpdateSessionAsync(Guid eventId, Guid sessionId, MyBackend.Modules.Events.Api.Admin.UpsertEventSessionRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminPagedResponseDto<MyBackend.Modules.Events.Api.Admin.AdminRegistrantDto>> ListRegistrationsAsync(Guid eventId, MyBackend.Modules.Events.Api.Admin.AdminRegistrationsQuery query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<MyBackend.Modules.Events.Api.Admin.AdminRegistrantDto> UpdateAttendanceAsync(Guid eventId, Guid registrationId, MyBackend.Modules.Events.Api.Admin.UpdateAttendanceRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
