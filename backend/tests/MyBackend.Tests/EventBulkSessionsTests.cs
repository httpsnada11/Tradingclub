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
using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;
using MyBackend.Shared.Audit;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventBulkSessionsTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset EventStart = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EventEnd = new(2026, 12, 30, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task BulkAddSessions_EqualThreeSessions_SucceedsAtomically()
    {
        var store = new BulkTestEventStore(CreateDetails(existingSessions: []));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        var result = await service.BulkAddSessionsAsync(
            EventId,
            new BulkCreateEventSessionsRequest
            {
                Sessions =
                [
                    new() { Title = "Session 1", StartsAtUtc = EventStart, EndsAtUtc = EventStart.AddHours(1), SortOrder = 1 },
                    new() { Title = "Session 2", StartsAtUtc = EventStart.AddHours(1), EndsAtUtc = EventStart.AddHours(2), SortOrder = 2 },
                    new() { Title = "Session 3", StartsAtUtc = EventStart.AddHours(2), EndsAtUtc = EventEnd, SortOrder = 3 }
                ]
            },
            CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.Equal(1, store.BulkCallCount);
        Assert.Equal(["Session 1", "Session 2", "Session 3"], result.Select(s => s.Title).ToArray());
    }

    [Fact]
    public async Task BulkAddSessions_WhenEventAlreadyHasSessions_ThrowsConflict()
    {
        var existing = new EventSession(Guid.NewGuid(), EventId, "Existing", EventStart, EventStart.AddHours(1), null, null, 1);
        var store = new BulkTestEventStore(CreateDetails([existing]));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        await Assert.ThrowsAsync<EventConflictException>(() =>
            service.BulkAddSessionsAsync(
                EventId,
                new BulkCreateEventSessionsRequest
                {
                    Sessions = [new() { Title = "S1", StartsAtUtc = EventStart, EndsAtUtc = EventEnd }]
                },
                CancellationToken.None));

        Assert.Equal(0, store.BulkCallCount);
    }

    [Fact]
    public async Task BulkAddSessions_WhenConcurrentInsertWinsInsideLock_PropagatesConflictWithZeroWrites()
    {
        var store = new BulkTestEventStore(CreateDetails([]))
        {
            ThrowConflictInBulk = new EventConflictException("Cannot auto-generate sessions because this event already has sessions.")
        };
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        await Assert.ThrowsAsync<EventConflictException>(() =>
            service.BulkAddSessionsAsync(
                EventId,
                new BulkCreateEventSessionsRequest
                {
                    Sessions = [new() { Title = "S1", StartsAtUtc = EventStart, EndsAtUtc = EventEnd }]
                },
                CancellationToken.None));

        Assert.Equal(1, store.BulkCallCount);
        Assert.Empty(store.CommittedSessions);
    }

    [Fact]
    public void ValidateBulkSessions_RejectsEmptyAndOverLimit()
    {
        Assert.Contains("sessions", EventValidation.ValidateBulkSessions([], EventStart, EventEnd).Keys);
        Assert.Contains("sessions", EventValidation.ValidateBulkSessions(null, EventStart, EventEnd).Keys);

        var tooMany = Enumerable.Range(0, 21)
            .Select(i => new UpsertEventSessionRequest
            {
                Title = $"S{i + 1}",
                StartsAtUtc = EventStart.AddMinutes(i),
                EndsAtUtc = EventStart.AddMinutes(i + 1)
            })
            .ToList();
        Assert.Contains("sessions", EventValidation.ValidateBulkSessions(tooMany, EventStart, EventEnd).Keys);
    }

    [Fact]
    public void ValidateBulkSessions_RejectsInsufficientDuration()
    {
        var start = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
        var end = start.AddMinutes(2);
        var sessions = new[]
        {
            new UpsertEventSessionRequest { Title = "S1", StartsAtUtc = start, EndsAtUtc = start.AddMinutes(1) },
            new UpsertEventSessionRequest { Title = "S2", StartsAtUtc = start.AddMinutes(1), EndsAtUtc = end },
            new UpsertEventSessionRequest { Title = "S3", StartsAtUtc = end, EndsAtUtc = end.AddMinutes(1) }
        };

        var errors = EventValidation.ValidateBulkSessions(sessions, start, end);
        Assert.Contains("sessions", errors.Keys);
    }

    [Fact]
    public void ValidateBulkSessions_RejectsOverlapsAndAllowsContiguous()
    {
        var overlapping = new[]
        {
            new UpsertEventSessionRequest { Title = "S1", StartsAtUtc = EventStart, EndsAtUtc = EventStart.AddMinutes(40) },
            new UpsertEventSessionRequest { Title = "S2", StartsAtUtc = EventStart.AddMinutes(30), EndsAtUtc = EventStart.AddMinutes(60) }
        };
        Assert.Contains("overlap", EventValidation.ValidateBulkSessions(overlapping, EventStart, EventEnd).Keys);

        var contiguous = new[]
        {
            new UpsertEventSessionRequest { Title = "S1", StartsAtUtc = EventStart, EndsAtUtc = EventStart.AddMinutes(30) },
            new UpsertEventSessionRequest { Title = "S2", StartsAtUtc = EventStart.AddMinutes(30), EndsAtUtc = EventStart.AddMinutes(60) }
        };
        Assert.Empty(EventValidation.ValidateBulkSessions(contiguous, EventStart, EventEnd));
    }

    [Fact]
    public void ValidateBulkSessions_UnevenSevenSessionsAndMultiDay_Succeeds()
    {
        var start = new DateTimeOffset(2026, 3, 29, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(2); // 48 hours = 2880 min across Europe/London DST date
        var sessions = new[]
        {
            new UpsertEventSessionRequest { Title = "Day 1", StartsAtUtc = start, EndsAtUtc = start.AddHours(24) },
            new UpsertEventSessionRequest { Title = "Day 2", StartsAtUtc = start.AddHours(24), EndsAtUtc = end }
        };
        Assert.Empty(EventValidation.ValidateBulkSessions(sessions, start, end));

        // 60 min / 7 uneven: 9,9,9,9,8,8,8
        var hourStart = EventStart;
        var hourEnd = EventStart.AddMinutes(60);
        var durations = new[] { 9, 9, 9, 9, 8, 8, 8 };
        var cursor = hourStart;
        var seven = new List<UpsertEventSessionRequest>();
        for (var i = 0; i < durations.Length; i++)
        {
            var next = cursor.AddMinutes(durations[i]);
            seven.Add(new UpsertEventSessionRequest { Title = $"S{i + 1}", StartsAtUtc = cursor, EndsAtUtc = next });
            cursor = next;
        }
        Assert.Empty(EventValidation.ValidateBulkSessions(seven, hourStart, hourEnd));
    }

    [Fact]
    public void ValidateBulkSessions_InvalidItem_ReportsIndexedFieldError()
    {
        var sessions = new[]
        {
            new UpsertEventSessionRequest { Title = "Valid", StartsAtUtc = EventStart, EndsAtUtc = EventStart.AddMinutes(30) },
            new UpsertEventSessionRequest { Title = "Out", StartsAtUtc = EventStart.AddMinutes(30), EndsAtUtc = EventEnd.AddMinutes(5) }
        };
        var errors = EventValidation.ValidateBulkSessions(sessions, EventStart, EventEnd);
        Assert.Contains("sessions[1].range", errors.Keys);
    }

    [Fact]
    public async Task BulkEndpoint_RequiresAdminAuth_AndReturns201()
    {
        var store = new BulkTestEventStore(CreateDetails([]));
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
        builder.Services.AddSingleton<IAuditLog>(new InMemoryAuditLog(TimeProvider.System));
        builder.Services.AddSingleton<IEventsService>(new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1))));
        builder.Services.AddSingleton<IEventsZoomService>(new StubEventsZoomService());

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseMiddleware<AuthMiddleware>();
        app.UseAuthorization();
        app.MapAdminEventsApi();
        await app.StartAsync();

        using var client = app.GetTestClient();
        var path = $"/api/admin/events/{EventId}/sessions/bulk";
        var payload = JsonSerializer.Serialize(new
        {
            sessions = new[]
            {
                new { title = "S1", startsAtUtc = "2026-12-30T10:00:00Z", endsAtUtc = "2026-12-30T11:30:00Z", sortOrder = 1 },
                new { title = "S2", startsAtUtc = "2026-12-30T11:30:00Z", endsAtUtc = "2026-12-30T13:00:00Z", sortOrder = 2 }
            }
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(path, new StringContent(payload, Encoding.UTF8, "application/json"))).StatusCode);

        using var customerReq = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        AddToken(customerReq, config, UserRoles.Customer, UserAudiences.Customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(customerReq)).StatusCode);

        using var adminReq = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        AddToken(adminReq, config, UserRoles.Admin, UserAudiences.Admin);
        var adminResp = await client.SendAsync(adminReq);
        Assert.Equal(HttpStatusCode.Created, adminResp.StatusCode);
        Assert.Equal(2, store.CommittedSessions.Count);
    }

    private static void AddToken(HttpRequestMessage req, IConfiguration config, string role, string audience)
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims:
            [
                new Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, "admin-1"),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience)
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token));
    }

    private static EventDetails CreateDetails(IReadOnlyList<EventSession> existingSessions)
        => new(
            new EventRecordModel(
                EventId, "bulk-test", "Bulk Test", null, EventType.Webinar, EventStatus.Draft, EventDeliveryMode.Offline,
                EventStart, EventEnd, "UTC", null, null, 20, false, null, "admin-1", EventStart.AddDays(-1), EventStart.AddDays(-1)),
            existingSessions);

    private sealed class BulkTestEventStore(EventDetails details) : IEventStore
    {
        public int BulkCallCount { get; private set; }
        public Exception? ThrowConflictInBulk { get; set; }
        public List<EventSession> CommittedSessions { get; } = [];

        public Task<EventDetails?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult<EventDetails?>(details);

        public Task<IReadOnlyList<EventSession>?> BulkAddSessionsAsync(
            Guid eventId,
            IReadOnlyList<EventSessionCommand> commands,
            CancellationToken cancellationToken)
        {
            BulkCallCount++;
            if (ThrowConflictInBulk is not null) throw ThrowConflictInBulk;
            var created = commands
                .Select(c => new EventSession(Guid.NewGuid(), eventId, c.Title, c.StartsAtUtc, c.EndsAtUtc, c.HostName, c.JoinUrl, c.SortOrder))
                .ToList();
            CommittedSessions.AddRange(created);
            return Task.FromResult<IReadOnlyList<EventSession>?>(created);
        }

        public Task<PagedResult<EventListItem>> ListPublishedAsync(DateTimeOffset nowUtc, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, EventType? type, bool upcomingOnly, string sort, int page, int pageSize, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventDetails?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationModel?> GetRegistrationAsync(Guid eventId, string userId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<int> CountActiveRegistrationsAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationModel> RegisterAsync(RegistrationCreateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationModel?> CancelRegistrationAsync(RegistrationCancelCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<PagedResult<AdminEventListItem>> ListAdminAsync(EventStatus? status, EventType? type, string sort, int page, int pageSize, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRecordModel> CreateEventAsync(EventCreateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRecordModel?> UpdateEventAsync(EventUpdateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRecordModel?> PublishEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRecordModel?> CancelEventAsync(EventCancelCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRecordModel?> CompleteEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventSession?> AddSessionAsync(EventSessionCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventSession?> UpdateSessionAsync(EventSessionCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<PagedResult<EventRegistrant>> ListRegistrationsAsync(Guid eventId, EventRegistrationStatus? status, EventAttendanceStatus? attendanceStatus, int page, int pageSize, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationModel?> UpdateAttendanceAsync(Guid eventId, Guid registrationId, EventAttendanceStatus attendanceStatus, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventZoomSessionContext?> GetZoomSessionContextAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> TryClaimZoomMeetingAsync(Guid eventId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task SaveZoomMeetingAsync(Guid eventId, Guid sessionId, EventZoomMeetingSave save, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
