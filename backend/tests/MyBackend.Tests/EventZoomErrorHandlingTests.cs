using System.Net;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Zoom.Domain;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventZoomErrorHandlingTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task CreateMeeting_WhenConfigMissing_MarksFailedNotUncertain_AndDoesNotLeakSecrets()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomConfigurationException("Missing Zoom configuration: Zoom:ClientSecret.")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("zoom_not_configured", ex.ZoomErrorCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.ZoomStatusCode);
        Assert.Equal("Zoom integration is not configured.", ex.Message);
        Assert.DoesNotContain("ClientSecret", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
        Assert.Equal("zoom_not_configured", store.LastSave?.LastSyncErrorCode);
    }

    [Fact]
    public async Task CreateMeeting_WhenOAuthTokenFails_MarksFailedNotUncertain_AndDoesNotLeakSecrets()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomTokenException("Zoom OAuth token request failed with status 401. secret-token")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("zoom_auth_failed", ex.ZoomErrorCode);
        Assert.Equal(HttpStatusCode.BadGateway, ex.ZoomStatusCode);
        Assert.Equal("Zoom authentication failed.", ex.Message);
        Assert.DoesNotContain("secret-token", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
        Assert.Equal("zoom_auth_failed", store.LastSave?.LastSyncErrorCode);
    }

    [Fact]
    public async Task CreateMeeting_When401Unauthorized_MarksFailedWithSafeMessage()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomApiUnauthorizedException("Zoom API rejected token", HttpStatusCode.Unauthorized)
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("unauthorized", ex.ZoomErrorCode);
        Assert.Equal("Zoom authentication was rejected.", ex.Message);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
    }

    [Fact]
    public async Task CreateMeeting_When403Forbidden_MarksFailedWithSafeMessage()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomApiException("forbidden", HttpStatusCode.Forbidden)
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("forbidden", ex.ZoomErrorCode);
        Assert.Equal("Zoom permission was denied.", ex.Message);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
    }

    [Fact]
    public async Task CreateMeeting_When429RateLimited_MarksFailedWithSafeMessage()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomApiException("rate limited", HttpStatusCode.TooManyRequests)
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("rate_limited", ex.ZoomErrorCode);
        Assert.Contains("rate limit", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
    }

    [Fact]
    public async Task CreateMeeting_WhenInvalidResponse_MarksOutcomeUnknownToPreventDuplicates()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomApiInvalidResponseException("malformed json")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Equal("invalid_response", ex.ZoomErrorCode);
        Assert.Equal(EventZoomSyncStatuses.Syncing, store.LastSave?.SyncStatus);
        Assert.Equal("create_outcome_unknown", store.LastSave?.LastSyncErrorCode);
    }

    [Fact]
    public void EventEndpointErrors_MapsConfigAndAuthErrorsToSafeHttpStatuses()
    {
        var configEx = new EventZoomRemoteException("Zoom integration is not configured.", HttpStatusCode.ServiceUnavailable, "zoom_not_configured");
        var authEx = new EventZoomRemoteException("Zoom authentication failed.", HttpStatusCode.BadGateway, "zoom_auth_failed");

        Assert.True(EventEndpointErrors.IsKnown(configEx));
        Assert.True(EventEndpointErrors.IsKnown(authEx));
        Assert.NotNull(EventEndpointErrors.ToProblem(configEx));
        Assert.NotNull(EventEndpointErrors.ToProblem(authEx));
    }

    private static EventsZoomService CreateService(FakeEventStore store, FakeZoomApiClient zoom)
        => new(store, zoom, new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)));

    private static EventZoomSessionContext CreateContext()
        => new(
            EventId,
            SessionId,
            "Event",
            "Desc",
            "draft",
            "UTC",
            new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc),
            "Session 1",
            new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 30, 11, 0, 0, DateTimeKind.Utc),
            0,
            null);
}
