using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Events;
using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;
using MyBackend.Modules.Zoom.Domain;
using MyBackend.Modules.Zoom.Domain.Ports;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventZoomManagementTests
{
    [Fact]
    public async Task Endpoints_RequireAuth_AndRejectCustomer()
    {
        await using var host = await ZoomTestHost.StartAsync(new StubEventsZoomService());

        var unauthenticated = await host.Client.SendAsync(new HttpRequestMessage(
            HttpMethod.Post,
            "/api/admin/events/00000000-0000-0000-0000-000000000001/sessions/00000000-0000-0000-0000-000000000002/zoom"));

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        using var customerRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/admin/events/00000000-0000-0000-0000-000000000001/sessions/00000000-0000-0000-0000-000000000002/zoom");
        host.AddToken(customerRequest, role: UserRoles.Customer, audience: UserAudiences.Customer);
        var customerResponse = await host.Client.SendAsync(customerRequest);

        Assert.Equal(HttpStatusCode.Forbidden, customerResponse.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoints_ReturnSafeDto_WithoutSensitiveZoomFields()
    {
        var service = new StubEventsZoomService
        {
            Status = CreateStatus()
        };
        await using var host = await ZoomTestHost.StartAsync(service);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/admin/events/11111111-1111-1111-1111-111111111111/sessions/22222222-2222-2222-2222-222222222222/zoom");
        host.AddToken(request, role: UserRoles.Admin, audience: UserAudiences.Admin);

        var response = await host.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("11111111-1111-1111-1111-111111111111", root.GetProperty("eventId").GetString());
        Assert.Equal("987654321", root.GetProperty("zoomMeetingId").GetString());
        Assert.Equal("synced", root.GetProperty("syncStatus").GetString());
        Assert.False(ContainsProperty(root, "start_url"));
        Assert.False(ContainsProperty(root, "startUrl"));
        Assert.False(ContainsProperty(root, "join_url"));
        Assert.False(ContainsProperty(root, "joinUrl"));
        Assert.False(ContainsProperty(root, "password"));
        Assert.False(ContainsProperty(root, "encrypted_password"));
        Assert.False(ContainsProperty(root, "encryptedPassword"));
        Assert.False(ContainsProperty(root, "authorization"));
        Assert.False(body.Contains("secret-token", StringComparison.Ordinal));
        Assert.False(body.Contains("super-secret-password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetUpdateDelete_SuccessPaths_ReturnExpectedResults()
    {
        var service = new StubEventsZoomService { Status = CreateStatus() };
        await using var host = await ZoomTestHost.StartAsync(service);
        var path = "/api/admin/events/11111111-1111-1111-1111-111111111111/sessions/22222222-2222-2222-2222-222222222222/zoom";

        using var getRequest = new HttpRequestMessage(HttpMethod.Get, path);
        host.AddToken(getRequest, role: UserRoles.Admin, audience: UserAudiences.Admin);
        var getResponse = await host.Client.SendAsync(getRequest);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, path);
        host.AddToken(updateRequest, role: UserRoles.Admin, audience: UserAudiences.Admin);
        var updateResponse = await host.Client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, path);
        host.AddToken(deleteRequest, role: UserRoles.Admin, audience: UserAudiences.Admin);
        var deleteResponse = await host.Client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(1, service.DeleteCalls);
    }

    [Fact]
    public async Task Endpoint_ReturnsNotFound_ForMissingEventOrSession()
    {
        var service = new StubEventsZoomService
        {
            ExceptionToThrow = new EventNotFoundException("Event missing session was not found.")
        };
        await using var host = await ZoomTestHost.StartAsync(service);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/admin/events/11111111-1111-1111-1111-111111111111/sessions/22222222-2222-2222-2222-222222222222/zoom");
        host.AddToken(request, role: UserRoles.Admin, audience: UserAudiences.Admin);

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Endpoint_MapsZoomRemoteFailures_ToSafeStatuses()
    {
        await AssertMappedStatus(new EventZoomRemoteException("Zoom unavailable", HttpStatusCode.Unauthorized, "unauthorized"), HttpStatusCode.BadGateway);
        await AssertMappedStatus(new EventZoomRemoteException("Zoom unavailable", HttpStatusCode.NotFound, "zoom_api_error"), HttpStatusCode.Conflict);
        await AssertMappedStatus(new EventZoomRemoteException("Zoom unavailable", HttpStatusCode.TooManyRequests, "zoom_api_error"), HttpStatusCode.ServiceUnavailable);
        await AssertMappedStatus(new EventZoomRemoteException("Zoom unavailable", HttpStatusCode.InternalServerError, "zoom_api_error"), HttpStatusCode.BadGateway);
        await AssertMappedStatus(new EventZoomRemoteException("Zoom unavailable", HttpStatusCode.RequestTimeout, "timeout"), HttpStatusCode.GatewayTimeout);
    }

    [Fact]
    public async Task CreateMeeting_Success_PersistsSyncedState()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext()
        };
        var zoom = new FakeZoomApiClient
        {
            CreateResult = CreateZoomDetails()
        };
        var service = CreateService(store, zoom);

        var result = await service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None);

        Assert.Equal("987654321", result.ZoomMeetingId);
        Assert.Equal(EventZoomSyncStatuses.Synced, result.SyncStatus);
        Assert.Equal("waiting", result.ZoomStatus);
        Assert.Equal(1, zoom.CreateCalls);
        Assert.Equal(EventZoomSyncStatuses.Synced, store.LastSave?.SyncStatus);
        Assert.Equal("987654321", store.LastSave?.ZoomMeetingId);
    }

    [Fact]
    public async Task CreateMeeting_WhenSessionAlreadyLinked_ThrowsConflictWithoutCallingZoom()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321")
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal(0, store.ClaimCalls);
        Assert.Equal(0, zoom.CreateCalls);
    }

    [Fact]
    public async Task CreateMeeting_WhenClaimRejected_ReportsConcurrentCreation()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(),
            ClaimResult = false
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("in progress", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.CreateCalls);
    }

    [Fact]
    public async Task CreateMeeting_WhenZoomFails_PersistsFailureAndThrows()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext()
        };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new ZoomApiException("Zoom API request failed.", HttpStatusCode.InternalServerError, "500", "boom")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.ZoomStatusCode);
        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
        Assert.Equal("500", store.LastSave?.LastSyncErrorCode);
    }

    [Fact]
    public async Task CreateMeeting_WhenPersistenceFailsAfterRemoteCreate_PreservesRemoteIdsWithoutDeleting()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(),
            SaveException = new DbUpdateException("db down"),
            SaveFailOnCall = 3 // 1=claim marker,2=remote-create marker,3=final synced save
        };
        var zoom = new FakeZoomApiClient
        {
            CreateResult = CreateZoomDetails()
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomPersistenceException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("preserved for manual recovery", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.DeleteCalls);
        Assert.Contains(store.Saves, s =>
            s.SyncStatus == EventZoomSyncStatuses.Failed
            && s.LastSyncErrorCode == "persistence_failed_remote_created"
            && s.ZoomMeetingId == "987654321"
            && s.ZoomMeetingUuid == "uuid-1");
    }

    [Fact]
    public async Task CreateMeeting_WhenClaimIsUncertain_BlocksAutomaticRetry()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext() with
            {
                Meeting = new EventZoomMeetingStatus(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    null,
                    null,
                    EventZoomSyncStatuses.Syncing,
                    new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                    "create_outcome_unknown",
                    null,
                    null,
                    null,
                    null,
                    null)
            }
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("outcome is unknown", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, store.ClaimCalls);
        Assert.Equal(0, zoom.CreateCalls);
    }

    [Fact]
    public async Task CreateMeeting_WhenZoomTimesOut_MarksOutcomeUnknownWithoutDeleting()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient { CreateException = new ZoomApiTimeoutException("timeout") };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal("create_outcome_unknown", store.LastSave?.LastSyncErrorCode);
        Assert.Equal(EventZoomSyncStatuses.Syncing, store.LastSave?.SyncStatus);
        Assert.Equal(0, zoom.DeleteCalls);
        Assert.Equal("timeout", ex.ZoomErrorCode);
    }

    [Fact]
    public async Task CreateMeeting_WhenRemoteCreatedButDbSaveFailed_ReconcilesOriginalMeeting()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext() with
            {
                Meeting = new EventZoomMeetingStatus(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    "987654321",
                    "uuid-1",
                    EventZoomSyncStatuses.Failed,
                    new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                    "persistence_failed_remote_created",
                    null, null, null, null, null)
            }
        };
        var zoom = new FakeZoomApiClient { CreateResult = CreateZoomDetails() };
        var service = CreateService(store, zoom);

        var result = await service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None);

        Assert.Equal("987654321", result.ZoomMeetingId);
        Assert.Equal(EventZoomSyncStatuses.Synced, result.SyncStatus);
        Assert.Equal(0, store.ClaimCalls);
        Assert.Equal(0, zoom.CreateCalls);
        Assert.Equal(1, zoom.GetCalls);
        Assert.Contains(store.Saves, s => s.SyncStatus == EventZoomSyncStatuses.Synced && s.ZoomMeetingId == "987654321");
    }

    [Fact]
    public async Task CreateMeeting_WhenRecoveryCannotIdentifyOriginalMeeting_BlocksRetry()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext() with
            {
                Meeting = new EventZoomMeetingStatus(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    "",
                    "uuid-1",
                    EventZoomSyncStatuses.Failed,
                    new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                    "persistence_failed_remote_created",
                    null, null, null, null, null)
            }
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("admin recovery is required", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.CreateCalls);
        Assert.Equal(0, zoom.GetCalls);
    }

    [Fact]
    public async Task CreateMeeting_WhenRecoveryFindsOriginalMeetingMissing_BlocksRetry()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext() with
            {
                Meeting = new EventZoomMeetingStatus(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    "987654321",
                    "uuid-1",
                    EventZoomSyncStatuses.Failed,
                    new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                    "persistence_failed_remote_created",
                    null, null, null, null, null)
            }
        };
        var zoom = new FakeZoomApiClient
        {
            GetException = new ZoomApiException("Zoom API request failed.", HttpStatusCode.NotFound, "3001", "not found")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("admin recovery is required", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.CreateCalls);
        Assert.Equal(1, zoom.GetCalls);
    }
    [Fact]
    public async Task GetMeeting_WhenRemoteMissing_MarksNotFoundAndThrows()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321")
        };
        var zoom = new FakeZoomApiClient
        {
            GetException = new ZoomApiException("Zoom API request failed.", HttpStatusCode.NotFound, "3001", "not found")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.GetMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, ex.ZoomStatusCode);
        Assert.Equal(EventZoomSyncStatuses.NotFound, store.LastSave?.SyncStatus);
    }

    [Fact]
    public async Task GetUpdate_WhenMissingEventOrSession_ThrowsNotFound()
    {
        var store = new FakeEventStore { Context = null };
        var service = CreateService(store, new FakeZoomApiClient());
        var eventId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await Assert.ThrowsAsync<EventNotFoundException>(() => service.GetMeetingAsync(eventId, sessionId, CancellationToken.None));
        await Assert.ThrowsAsync<EventNotFoundException>(() => service.UpdateMeetingAsync(eventId, sessionId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMeeting_Success_CallsZoomAndPersistsSyncedState()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1")
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        var result = await service.UpdateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None);

        Assert.Equal(1, zoom.UpdateCalls);
        Assert.Equal(987654321L, zoom.LastUpdatedMeetingId);
        Assert.Equal(EventZoomSyncStatuses.Synced, result.SyncStatus);
        Assert.Equal(EventZoomSyncStatuses.Synced, store.LastSave?.SyncStatus);
    }

    [Fact]
    public async Task DeleteMeeting_WhenActiveRegistrationsExist_ThrowsConflict()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321", activeRegistrations: 2)
        };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.DeleteMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal(0, zoom.DeleteCalls);
    }

    [Fact]
    public async Task DeleteMeeting_WhenZoomReturnsNotFound_TreatsAsDeletedAndClearsLocalLink()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1")
        };
        var zoom = new FakeZoomApiClient
        {
            DeleteException = new ZoomApiException("Zoom API request failed.", HttpStatusCode.NotFound, "3001", "missing")
        };
        var service = CreateService(store, zoom);

        await service.DeleteMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None);

        Assert.Equal(1, zoom.DeleteCalls);
        Assert.Equal(EventZoomSyncStatuses.NotSynced, store.LastSave?.SyncStatus);
        Assert.Null(store.LastSave?.ZoomMeetingId);
        Assert.Null(store.LastSave?.ZoomMeetingUuid);
    }

    [Fact]
    public async Task DeleteMeeting_WhenZoomFails_PreservesLocalLinkAndPersistsFailure()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1")
        };
        var zoom = new FakeZoomApiClient
        {
            DeleteException = new ZoomApiException("Zoom API request failed.", HttpStatusCode.InternalServerError, "500", "boom")
        };
        var service = CreateService(store, zoom);

        await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.DeleteMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal(EventZoomSyncStatuses.Failed, store.LastSave?.SyncStatus);
        Assert.Equal("987654321", store.LastSave?.ZoomMeetingId);
        Assert.Equal("uuid-1", store.LastSave?.ZoomMeetingUuid);
    }

    [Fact]
    public async Task CreateMeeting_WhenRecoverySaveFailsAfterRemoteCreate_ThrowsPersistenceAndKeepsRemoteIds()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(),
            SaveException = new DbUpdateException("db down"),
            SaveFailOnCall = 3 // 1=claim marker,2=remote-create marker,3=final synced save; recovery (4th) also fails
        };
        // Make every save from 3rd onward fail (final + recovery attempt)
        store.FailSavesFromCall = 3;
        var zoom = new FakeZoomApiClient { CreateResult = CreateZoomDetails() };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomPersistenceException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("preserved for manual recovery", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.DeleteCalls);
        Assert.Contains(store.Saves, s =>
            s.LastSyncErrorCode == "persistence_failed_remote_created"
            && s.ZoomMeetingId == "987654321"
            && s.ZoomMeetingUuid == "uuid-1");
        Assert.True(store.SaveCalls >= 4); // final + recovery attempted
    }

    [Fact]
    public async Task CreateMeeting_WhenCancelledAfterZoomCreate_PersistsIdsForManualRecovery()
    {
        using var cts = new CancellationTokenSource();
        var store = new FakeEventStore
        {
            Context = CreateContext(),
            ThrowOperationCanceledOnSaveCall = 3, // final save sees cancelled token
            CancelOnSaveCall = 3,
            CancellationTokenSourceToCancel = cts
        };
        var zoom = new FakeZoomApiClient { CreateResult = CreateZoomDetails() };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomPersistenceException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, cts.Token));

        Assert.Contains("preserved for manual recovery", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, zoom.DeleteCalls);
        Assert.Contains(store.Saves, s =>
            s.SyncStatus == EventZoomSyncStatuses.Failed
            && s.LastSyncErrorCode == "persistence_failed_remote_created"
            && s.ZoomMeetingId == "987654321"
            && s.ZoomMeetingUuid == "uuid-1");
    }

    [Fact]
    public async Task CreateMeeting_WhenZoomCreateRequestCancelledByTransport_MarksOutcomeUnknown()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateException = new OperationCanceledException("transport timeout")
        };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomRemoteException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Equal("timeout", ex.ZoomErrorCode);
        Assert.Equal(0, zoom.DeleteCalls);
        Assert.Contains(store.Saves, s =>
            s.SyncStatus == EventZoomSyncStatuses.Syncing
            && s.LastSyncErrorCode == "create_outcome_unknown");
    }

    [Fact]
    public async Task CreateMeeting_AfterUncertainOutcome_BlocksDuplicateCreate()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext() with
            {
                Meeting = new EventZoomMeetingStatus(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    null,
                    null,
                    EventZoomSyncStatuses.Syncing,
                    new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                    "remote_create_requested",
                    null, null, null, null, null)
            }
        };
        var zoom = new FakeZoomApiClient { CreateResult = CreateZoomDetails() };
        var service = CreateService(store, zoom);

        var ex = await Assert.ThrowsAsync<EventZoomConflictException>(() =>
            service.CreateMeetingAsync(store.Context.EventId, store.Context.SessionId, CancellationToken.None));

        Assert.Contains("outcome is unknown", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, store.ClaimCalls);
        Assert.Equal(0, zoom.CreateCalls);
    }

    private static async Task AssertMappedStatus(Exception exception, HttpStatusCode expectedStatus)
    {
        var service = new StubEventsZoomService { ExceptionToThrow = exception };
        await using var host = await ZoomTestHost.StartAsync(service);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/admin/events/11111111-1111-1111-1111-111111111111/sessions/22222222-2222-2222-2222-222222222222/zoom");
        host.AddToken(request, role: UserRoles.Admin, audience: UserAudiences.Admin);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    private static EventsZoomService CreateService(FakeEventStore store, FakeZoomApiClient zoom)
        => new(store, zoom, new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)));

    private static EventZoomSessionContext CreateContext(
        string? meetingId = null,
        string? meetingUuid = null,
        int activeRegistrations = 0,
        string eventStatus = "published")
    {
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var sessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var meeting = meetingId is null && meetingUuid is null
            ? null
            : new EventZoomMeetingStatus(
                eventId,
                sessionId,
                meetingId,
                meetingUuid,
                EventZoomSyncStatuses.Synced,
                new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc),
                null,
                "Topic",
                "2026-01-02T10:00:00",
                60,
                "UTC",
                "waiting");

        return new EventZoomSessionContext(
            eventId,
            sessionId,
            "Event title",
            "Event description",
            eventStatus,
            "UTC",
            new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 2, 11, 0, 0, DateTimeKind.Utc),
            "Session title",
            new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 1, 2, 11, 0, 0, DateTimeKind.Utc),
            activeRegistrations,
            meeting);
    }

        private static ZoomMeetingDetails CreateZoomDetails()
        => new(
            987654321L,
            "uuid-1",
            "Session title",
            2,
            "2026-01-02T10:00:00",
            60,
            "UTC",
            "Event description",
            "waiting",
            "host-1",
            DateTime.UtcNow.ToString("O"),
            "https://zoom.us/j/987654321",
            "https://zoom.us/s/987654321?zak=secret-token",
            "super-secret-password",
            "encrypted-secret");

    private static EventZoomMeetingStatus CreateStatus()
        => new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "987654321",
            "uuid-1",
            EventZoomSyncStatuses.Synced,
            new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
            null,
            "Session title",
            "2026-01-02T10:00:00",
            60,
            "UTC",
            "waiting");

    private static bool ContainsProperty(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (ContainsProperty(property.Value, name))
            {
                return true;
            }
        }

        return false;
    }
}

internal sealed class StubEventsZoomService : IEventsZoomService
{
    public EventZoomMeetingStatus Status { get; set; } = EventZoomManagementTests_CreateStatus();
    public Exception? ExceptionToThrow { get; set; }
    public int DeleteCalls { get; private set; }

    public Task<EventZoomMeetingStatus> CreateMeetingAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken)
        => ReturnOrThrow();

    public Task<EventZoomMeetingStatus> GetMeetingAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken)
        => ReturnOrThrow();

    public Task<EventZoomMeetingStatus> UpdateMeetingAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken)
        => ReturnOrThrow();

    public Task DeleteMeetingAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken)
    {
        DeleteCalls++;
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.CompletedTask;
    }

    private Task<EventZoomMeetingStatus> ReturnOrThrow()
    {
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(Status);
    }

    private static EventZoomMeetingStatus EventZoomManagementTests_CreateStatus()
        => new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "987654321",
            "uuid-1",
            EventZoomSyncStatuses.Synced,
            new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
            null,
            "Session title",
            "2026-01-02T10:00:00",
            60,
            "UTC",
            "waiting");
}

internal sealed class FakeEventStore : IEventStore
{
    public EventZoomSessionContext? Context { get; set; }
    public bool ClaimResult { get; set; } = true;
    public Exception? SaveException { get; set; }
    public int ClaimCalls { get; private set; }
    public EventZoomMeetingSave? LastSave { get; private set; }
    public List<EventZoomMeetingSave> Saves { get; } = new();
    public int SaveFailOnCall { get; set; }
    public int? FailSavesFromCall { get; set; }
    public int SaveCalls => Saves.Count;
    public int? ThrowOperationCanceledOnSaveCall { get; set; }
    public int? CancelOnSaveCall { get; set; }
    public CancellationTokenSource? CancellationTokenSourceToCancel { get; set; }

    public Task<EventZoomSessionContext?> GetZoomSessionContextAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken)
        => Task.FromResult(Context);

    public Task<bool> TryClaimZoomMeetingAsync(Guid eventId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ClaimCalls++;
        return Task.FromResult(ClaimResult);
    }

    public Task SaveZoomMeetingAsync(Guid eventId, Guid sessionId, EventZoomMeetingSave save, CancellationToken cancellationToken)
    {
        LastSave = save;
        Saves.Add(save);
        if (CancelOnSaveCall.HasValue && Saves.Count == CancelOnSaveCall.Value)
        {
            CancellationTokenSourceToCancel?.Cancel();
        }
        if (ThrowOperationCanceledOnSaveCall.HasValue && Saves.Count == ThrowOperationCanceledOnSaveCall.Value)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        var failByExact = SaveFailOnCall > 0 && Saves.Count == SaveFailOnCall;
        var failByRange = FailSavesFromCall.HasValue && Saves.Count >= FailSavesFromCall.Value;
        var failByDefault = SaveFailOnCall <= 0 && !FailSavesFromCall.HasValue;
        if (SaveException is not null && (failByExact || failByRange || failByDefault))
        {
            throw SaveException;
        }

        return Task.CompletedTask;
    }

    public Task<PagedResult<EventListItem>> ListPublishedAsync(DateTimeOffset nowUtc, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, EventType? type, bool upcomingOnly, string sort, int page, int pageSize, string? currentUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventDetails?> GetPublishedBySlugAsync(string slug, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRegistrationModel?> GetRegistrationAsync(Guid eventId, string userId, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<int> CountActiveRegistrationsAsync(Guid eventId, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRegistrationModel> RegisterAsync(RegistrationCreateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRegistrationModel?> CancelRegistrationAsync(RegistrationCancelCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<PagedResult<AdminEventListItem>> ListAdminAsync(EventStatus? status, EventType? type, string sort, int page, int pageSize, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventDetails?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRecordModel> CreateEventAsync(EventCreateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRecordModel?> UpdateEventAsync(EventUpdateCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRecordModel?> PublishEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRecordModel?> CancelEventAsync(EventCancelCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRecordModel?> CompleteEventAsync(Guid eventId, DateTimeOffset nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventSession?> AddSessionAsync(EventSessionCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<IReadOnlyList<EventSession>?> BulkAddSessionsAsync(Guid eventId, IReadOnlyList<EventSessionCommand> commands, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventSession?> UpdateSessionAsync(EventSessionCommand command, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<bool> DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<PagedResult<EventRegistrant>> ListRegistrationsAsync(Guid eventId, EventRegistrationStatus? status, EventAttendanceStatus? attendanceStatus, int page, int pageSize, CancellationToken cancellationToken) => throw new NotImplementedException();
    public Task<EventRegistrationModel?> UpdateAttendanceAsync(Guid eventId, Guid registrationId, EventAttendanceStatus attendanceStatus, CancellationToken cancellationToken) => throw new NotImplementedException();
}
internal sealed class FakeZoomApiClient : IZoomApiClient
{
    public ZoomMeetingDetails CreateResult { get; set; } = new(987654321L, "uuid-1", "Topic", 2, "2026-01-02T10:00:00", 60, "UTC", "Agenda", "https://zoom.us/j/987654321", "https://zoom.us/s/987654321?zak=secret-token", "super-secret-password", "encrypted-secret", "waiting", "host-1", DateTime.UtcNow.ToString("O"));
    public Exception? CreateException { get; set; }
    public Exception? GetException { get; set; }
    public Exception? UpdateException { get; set; }
    public Exception? DeleteException { get; set; }
    public int CreateCalls { get; private set; }
    public int GetCalls { get; private set; }
    public int UpdateCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public long? LastUpdatedMeetingId { get; private set; }
    public long? LastDeletedMeetingId { get; private set; }

    public Task<ZoomMeetingDetails> CreateMeetingAsync(ZoomMeetingCreateRequest request, CancellationToken cancellationToken = default)
    {
        CreateCalls++;
        if (CreateException is not null) throw CreateException;
        return Task.FromResult(CreateResult);
    }

    public Task<ZoomMeetingDetails> GetMeetingAsync(long meetingId, CancellationToken cancellationToken = default)
    {
        GetCalls++;
        if (GetException is not null) throw GetException;
        return Task.FromResult(CreateResult);
    }

    public Task UpdateMeetingAsync(long meetingId, ZoomMeetingUpdateRequest request, CancellationToken cancellationToken = default)
    {
        UpdateCalls++;
        LastUpdatedMeetingId = meetingId;
        if (UpdateException is not null) throw UpdateException;
        return Task.CompletedTask;
    }

    public Task DeleteMeetingAsync(long meetingId, CancellationToken cancellationToken = default)
    {
        DeleteCalls++;
        LastDeletedMeetingId = meetingId;
        if (DeleteException is not null) throw DeleteException;
        return Task.CompletedTask;
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class ZoomTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly IConfiguration _config;

    private ZoomTestHost(WebApplication app, HttpClient client, IConfiguration config)
    {
        _app = app;
        Client = client;
        _config = config;
    }

    public HttpClient Client { get; }

    public static async Task<ZoomTestHost> StartAsync(IEventsZoomService zoomService)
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
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.AddSingleton(zoomService);
        // Endpoints are mapped; avoid registering real event services that need DB/Zoom infra.

        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseMiddleware<AuthMiddleware>();
        app.UseAuthorization();
        var group = app.MapGroup("/api/admin/events").RequireAuthorization(AuthorizationPolicies.AdminOnly);
        group.MapPost("/{eventId:guid}/sessions/{sessionId:guid}/zoom", async Task<Microsoft.AspNetCore.Http.IResult> (Guid eventId, Guid sessionId, IEventsZoomService zoom, CancellationToken ct) =>
        {
            try { var result = await zoom.CreateMeetingAsync(eventId, sessionId, ct); return Microsoft.AspNetCore.Http.Results.Ok(ToDtoLocal(result)); }
            catch (Exception ex) when (MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.IsKnown(ex)) { return MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.ToProblem(ex); }
        });
        group.MapGet("/{eventId:guid}/sessions/{sessionId:guid}/zoom", async Task<Microsoft.AspNetCore.Http.IResult> (Guid eventId, Guid sessionId, IEventsZoomService zoom, CancellationToken ct) =>
        {
            try { var result = await zoom.GetMeetingAsync(eventId, sessionId, ct); return Microsoft.AspNetCore.Http.Results.Ok(ToDtoLocal(result)); }
            catch (Exception ex) when (MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.IsKnown(ex)) { return MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.ToProblem(ex); }
        });
        group.MapPut("/{eventId:guid}/sessions/{sessionId:guid}/zoom", async Task<Microsoft.AspNetCore.Http.IResult> (Guid eventId, Guid sessionId, IEventsZoomService zoom, CancellationToken ct) =>
        {
            try { var result = await zoom.UpdateMeetingAsync(eventId, sessionId, ct); return Microsoft.AspNetCore.Http.Results.Ok(ToDtoLocal(result)); }
            catch (Exception ex) when (MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.IsKnown(ex)) { return MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.ToProblem(ex); }
        });
        group.MapDelete("/{eventId:guid}/sessions/{sessionId:guid}/zoom", async Task<Microsoft.AspNetCore.Http.IResult> (Guid eventId, Guid sessionId, IEventsZoomService zoom, CancellationToken ct) =>
        {
            try { await zoom.DeleteMeetingAsync(eventId, sessionId, ct); return Microsoft.AspNetCore.Http.Results.NoContent(); }
            catch (Exception ex) when (MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.IsKnown(ex)) { return MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.ToProblem(ex); }
        });

        static AdminEventZoomMeetingDto ToDtoLocal(EventZoomMeetingStatus status)
            => new(status.EventId, status.SessionId, status.HasLocalLink, status.ZoomMeetingId, status.SyncStatus, status.LastSyncedAtUtc, status.LastSyncErrorCode, status.Topic, status.StartTime, status.Duration, status.Timezone, status.ZoomStatus);        await app.StartAsync();
        return new ZoomTestHost(app, app.GetTestClient(), config);
    }

    public void AddToken(HttpRequestMessage request, string role, string audience)
    {
        var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims:
            [
                new Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, "admin-1"),
                new Claim(ClaimTypes.NameIdentifier, "admin-1"),
                new Claim(ClaimTypes.Name, "Admin"),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience)
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}