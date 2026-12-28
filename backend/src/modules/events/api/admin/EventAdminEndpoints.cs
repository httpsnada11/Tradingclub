using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Shared.Audit;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Events.Api.Admin;

public static class AdminEventEndpoints
{
    public static IEndpointRouteBuilder MapAdminEventsApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/admin/events")
            .WithTags("Events (admin)")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapGet("", ListEvents)
            .WithName("GetAdminEvents");

        group.MapPost("", CreateEvent)
            .WithName("CreateAdminEvent");

        group.MapGet("/{eventId:guid}", GetEvent)
            .WithName("GetAdminEventById");

        group.MapPut("/{eventId:guid}", UpdateEvent)
            .WithName("UpdateAdminEvent");

        group.MapPost("/{eventId:guid}/publish", PublishEvent)
            .WithName("PublishAdminEvent");

        group.MapPost("/{eventId:guid}/cancel", CancelEvent)
            .WithName("CancelAdminEvent");

        group.MapPost("/{eventId:guid}/complete", CompleteEvent)
            .WithName("CompleteAdminEvent");

        group.MapPost("/{eventId:guid}/sessions", AddSession)
            .WithName("AddAdminEventSession");

        group.MapPost("/{eventId:guid}/sessions/bulk", BulkAddSessions)
            .WithName("BulkAddAdminEventSessions");

        group.MapPut("/{eventId:guid}/sessions/{sessionId:guid}", UpdateSession)
            .WithName("UpdateAdminEventSession");

        group.MapDelete("/{eventId:guid}/sessions/{sessionId:guid}", DeleteSession)
            .WithName("DeleteAdminEventSession");

        group.MapGet("/{eventId:guid}/registrations", ListRegistrations)
            .WithName("GetAdminEventRegistrations");

        group.MapPatch("/{eventId:guid}/registrations/{registrationId:guid}/attendance", UpdateAttendance)
            .WithName("UpdateAdminEventAttendance");

        group.MapPost("/{eventId:guid}/sessions/{sessionId:guid}/zoom", CreateZoomMeeting)
            .WithName("CreateAdminEventSessionZoomMeeting");

        group.MapGet("/{eventId:guid}/sessions/{sessionId:guid}/zoom", GetZoomMeeting)
            .WithName("GetAdminEventSessionZoomMeeting");

        group.MapPut("/{eventId:guid}/sessions/{sessionId:guid}/zoom", UpdateZoomMeeting)
            .WithName("UpdateAdminEventSessionZoomMeeting");

        group.MapDelete("/{eventId:guid}/sessions/{sessionId:guid}/zoom", DeleteZoomMeeting)
            .WithName("DeleteAdminEventSessionZoomMeeting");

        return app;
    }

    private static async Task<IResult> ListEvents(
        [AsParameters] AdminEventListQuery query,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.ListAdminEventsAsync(query, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> CreateEvent(
        [FromBody] CreateEventRequest request,
        ICurrentUser currentUser,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.CreateEventAsync(request, currentUser.UserId, cancellationToken);
            return Results.Created($"/api/admin/events/{result.Id}", result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> GetEvent(
        Guid eventId,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.GetAdminEventAsync(eventId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> UpdateEvent(
        Guid eventId,
        [FromBody] UpdateEventRequest request,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.UpdateEventAsync(eventId, request, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> PublishEvent(
        Guid eventId,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.PublishEventAsync(eventId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> CancelEvent(
        Guid eventId,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.CancelEventAsync(eventId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> CompleteEvent(
        Guid eventId,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.CompleteEventAsync(eventId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> AddSession(
        Guid eventId,
        [FromBody] UpsertEventSessionRequest request,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.AddSessionAsync(eventId, request, cancellationToken);
            return Results.Created($"/api/admin/events/{eventId}/sessions/{result.Id}", result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> BulkAddSessions(
        Guid eventId,
        [FromBody] BulkCreateEventSessionsRequest request,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.BulkAddSessionsAsync(eventId, request, cancellationToken);
            return Results.Created($"/api/admin/events/{eventId}/sessions", result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> UpdateSession(
        Guid eventId,
        Guid sessionId,
        [FromBody] UpsertEventSessionRequest request,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.UpdateSessionAsync(eventId, sessionId, request, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> DeleteSession(
        Guid eventId,
        Guid sessionId,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            await events.DeleteSessionAsync(eventId, sessionId, cancellationToken);
            return Results.NoContent();
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> ListRegistrations(
        Guid eventId,
        [AsParameters] AdminRegistrationsQuery query,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.ListRegistrationsAsync(eventId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> UpdateAttendance(
        Guid eventId,
        Guid registrationId,
        [FromBody] UpdateAttendanceRequest request,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.UpdateAttendanceAsync(eventId, registrationId, request, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> CreateZoomMeeting(
        Guid eventId,
        Guid sessionId,
        ICurrentUser currentUser,
        IAuditLog auditLog,
        IEventsZoomService zoom,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await zoom.CreateMeetingAsync(eventId, sessionId, cancellationToken);
            RecordZoomAudit(auditLog, currentUser, "events.zoom.create", eventId, sessionId, "succeeded", result.ZoomMeetingId, result.SyncStatus, null);
            return Results.Ok(ToDto(result));
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            RecordZoomAudit(auditLog, currentUser, "events.zoom.create", eventId, sessionId, "failed", null, null, exception);
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> GetZoomMeeting(
        Guid eventId,
        Guid sessionId,
        IEventsZoomService zoom,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await zoom.GetMeetingAsync(eventId, sessionId, cancellationToken);
            return Results.Ok(ToDto(result));
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> UpdateZoomMeeting(
        Guid eventId,
        Guid sessionId,
        ICurrentUser currentUser,
        IAuditLog auditLog,
        IEventsZoomService zoom,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await zoom.UpdateMeetingAsync(eventId, sessionId, cancellationToken);
            RecordZoomAudit(auditLog, currentUser, "events.zoom.update", eventId, sessionId, "succeeded", result.ZoomMeetingId, result.SyncStatus, null);
            return Results.Ok(ToDto(result));
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            RecordZoomAudit(auditLog, currentUser, "events.zoom.update", eventId, sessionId, "failed", null, null, exception);
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> DeleteZoomMeeting(
        Guid eventId,
        Guid sessionId,
        ICurrentUser currentUser,
        IAuditLog auditLog,
        IEventsZoomService zoom,
        CancellationToken cancellationToken)
    {
        try
        {
            await zoom.DeleteMeetingAsync(eventId, sessionId, cancellationToken);
            RecordZoomAudit(auditLog, currentUser, "events.zoom.delete", eventId, sessionId, "succeeded", null, EventZoomSyncStatuses.NotSynced, null);
            return Results.NoContent();
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            RecordZoomAudit(auditLog, currentUser, "events.zoom.delete", eventId, sessionId, "failed", null, null, exception);
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static void RecordZoomAudit(
        IAuditLog auditLog,
        ICurrentUser currentUser,
        string action,
        Guid eventId,
        Guid sessionId,
        string outcome,
        string? zoomMeetingId,
        string? syncStatus,
        Exception? exception)
    {
        var metadata = new Dictionary<string, string?>
        {
            ["eventId"] = eventId.ToString(),
            ["sessionId"] = sessionId.ToString(),
            ["outcome"] = outcome
        };

        if (!string.IsNullOrWhiteSpace(zoomMeetingId))
            metadata["zoomMeetingId"] = zoomMeetingId;

        if (!string.IsNullOrWhiteSpace(syncStatus))
            metadata["syncStatus"] = syncStatus;

        if (exception is not null)
        {
            metadata["errorType"] = exception.GetType().Name;
            if (exception is EventZoomRemoteException remote && !string.IsNullOrWhiteSpace(remote.ZoomErrorCode))
                metadata["errorCode"] = remote.ZoomErrorCode;
        }

        auditLog.Record(
            string.IsNullOrWhiteSpace(currentUser.UserId) ? "unknown" : currentUser.UserId,
            action,
            $"event:{eventId}/session:{sessionId}/zoom",
            metadata);
    }

    private static AdminEventZoomMeetingDto ToDto(EventZoomMeetingStatus status)
        => new(
            status.EventId,
            status.SessionId,
            status.HasLocalLink,
            status.ZoomMeetingId,
            status.SyncStatus,
            status.LastSyncedAtUtc,
            status.LastSyncErrorCode,
            status.Topic,
            status.StartTime,
            status.Duration,
            status.Timezone,
            status.ZoomStatus);
}
