using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;
using MyBackend.Modules.Zoom.Domain;
using MyBackend.Modules.Zoom.Domain.Ports;

namespace MyBackend.Modules.Events.Application;

public sealed class EventsZoomService(
    IEventStore store,
    IZoomApiClient zoomClient,
    TimeProvider timeProvider,
    ILogger<EventsZoomService>? logger = null) : IEventsZoomService
{
    private static readonly TimeSpan StaleClaimThreshold = TimeSpan.FromMinutes(2);
    private const string ErrorClaimAcquired = "claim_acquired";
    private const string ErrorRemoteCreateRequested = "remote_create_requested";
    private const string ErrorCreateOutcomeUnknown = "create_outcome_unknown";
    private const string ErrorPersistenceFailedRemoteCreated = "persistence_failed_remote_created";

    public async Task<EventZoomMeetingStatus> CreateMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var context = await LoadContextAsync(eventId, sessionId, cancellationToken);
        EnsureSchedulable(context);

        if (context.Meeting?.HasLocalLink == true)
        {
            // Safe recovery: if DB failed after remote create, verify the original meeting exists
            // and reconcile local state. Never create a second Zoom meeting.
            if (CanRecoverExistingMeeting(context.Meeting))
            {
                return await ReconcileExistingMeetingAsync(context, cancellationToken);
            }

            throw new EventZoomConflictException("This session already has a Zoom meeting.");
        }

        if (IsUncertainOutcome(context.Meeting))
        {
            throw new EventZoomConflictException(
                "Previous Zoom meeting creation outcome is unknown. Automatic retry is blocked to prevent duplicate meetings; manual reconciliation is required.");
        }

        if (!await TryClaimAsync(eventId, sessionId, cancellationToken))
        {
            throw new EventZoomConflictException("Zoom meeting creation is already in progress for this session.");
        }

        // Mark claim as "remote call not yet issued" so stale recovery is safe before create.
        await TryMarkClaimPhaseAsync(context, ErrorClaimAcquired, cancellationToken);

        ZoomMeetingDetails details;
        try
        {
            await TryMarkClaimPhaseAsync(context, ErrorRemoteCreateRequested, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsPersistenceFailure(exception) || exception is OperationCanceledException)
        {
            await TrySaveFailureAsync(
                context,
                EventZoomSyncStatuses.Syncing,
                ErrorCreateOutcomeUnknown,
                CancellationToken.None);
            throw new EventZoomPersistenceException(
                "Could not persist Zoom meeting claim state before remote creation; automatic retry is blocked to prevent duplicates.",
                exception);
        }

        try
        {
            details = await zoomClient.CreateMeetingAsync(BuildCreateRequest(context), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await TrySaveFailureAsync(
                context,
                EventZoomSyncStatuses.Syncing,
                "create_outcome_unknown",
                CancellationToken.None);
            throw;
        }
        catch (Exception exception) when (IsZoomFailure(exception, cancellationToken)
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            var uncertain = IsUncertainCreateFailure(exception, cancellationToken)
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
            var errorCode = ErrorCodeFrom(exception);
            await TrySaveFailureAsync(
                context,
                uncertain ? EventZoomSyncStatuses.Syncing : EventZoomSyncStatuses.Failed,
                uncertain ? ErrorCreateOutcomeUnknown : errorCode,
                CancellationToken.None);
            LogSafeZoomFailure("create", context, errorCode, ZoomStatusCode(exception));
            if (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                throw new EventZoomRemoteException(
                    "Zoom meeting creation outcome is unknown; automatic retry is blocked to prevent duplicates.",
                    null,
                    "timeout",
                    exception);
            }
            throw ToRemoteException(
                uncertain
                    ? "Zoom meeting creation outcome is unknown; automatic retry is blocked to prevent duplicates."
                    : SafeFailureMessage("Zoom meeting creation failed.", exception),
                exception);
        }

        var save = BuildSyncedSave(context, details, NowUtc());
        try
        {
            await SaveAsync(eventId, sessionId, save, CancellationToken.None);
        }
        catch (Exception exception) when (IsPersistenceFailure(exception) || exception is OperationCanceledException)
        {
            // Preserve remote meeting identifiers for manual recovery; do not auto-delete.
            var recoverySave = save with
            {
                SyncStatus = EventZoomSyncStatuses.Failed,
                LastSyncErrorCode = "persistence_failed_remote_created",
                LastSyncedAtUtc = NowUtc(),
                UpdatedAtUtc = NowUtc(),
                ZoomStatus = Normalize(details.Status) ?? EventZoomSyncStatuses.Failed
            };
            try
            {
                await SaveAsync(eventId, sessionId, recoverySave, CancellationToken.None);
            }
            catch (Exception recoveryEx) when (IsPersistenceFailure(recoveryEx))
            {
                // Remote meeting exists; local state could not be persisted.
            }

            throw new EventZoomPersistenceException(
                "Zoom meeting was created remotely but local persistence failed; meeting identifiers were preserved for manual recovery.",
                exception);
        }

        return BuildStatus(context, save);
    }

    public async Task<EventZoomMeetingStatus> GetMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var context = await LoadContextAsync(eventId, sessionId, cancellationToken);
        var meetingId = ParseMeetingId(context);

        ZoomMeetingDetails details;
        try
        {
            details = await zoomClient.GetMeetingAsync(meetingId, cancellationToken);
        }
        catch (Exception exception) when (IsZoomFailure(exception, cancellationToken))
        {
            var errorCode = ErrorCodeFrom(exception);
            var status = ZoomStatusCode(exception) == HttpStatusCode.NotFound
                ? EventZoomSyncStatuses.NotFound
                : EventZoomSyncStatuses.Failed;
            await TrySaveFailureAsync(context, status, errorCode, cancellationToken);
            LogSafeZoomFailure("get", context, errorCode, ZoomStatusCode(exception));
            throw ToRemoteException(SafeFailureMessage("Zoom meeting retrieval failed.", exception), exception);
        }

        var save = BuildSyncedSave(context, details, NowUtc());
        await SaveAsync(eventId, sessionId, save, cancellationToken);
        return BuildStatus(context, save);
    }

    public async Task<EventZoomMeetingStatus> UpdateMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var context = await LoadContextAsync(eventId, sessionId, cancellationToken);
        EnsureSchedulable(context);
        var meetingId = ParseMeetingId(context);

        try
        {
            await zoomClient.UpdateMeetingAsync(meetingId, BuildUpdateRequest(context), cancellationToken);
        }
        catch (Exception exception) when (IsZoomFailure(exception, cancellationToken))
        {
            var errorCode = ErrorCodeFrom(exception);
            await TrySaveFailureAsync(
                context,
                EventZoomSyncStatuses.Failed,
                errorCode,
                cancellationToken);
            LogSafeZoomFailure("update", context, errorCode, ZoomStatusCode(exception));
            throw ToRemoteException(SafeFailureMessage("Zoom meeting update failed.", exception), exception);
        }

        var now = NowUtc();
        var save = new EventZoomMeetingSave(
            Normalize(context.Meeting?.ZoomMeetingId),
            Normalize(context.Meeting?.ZoomMeetingUuid),
            EventZoomSyncStatuses.Synced,
            now,
            null,
            now,
            BuildTopic(context),
            BuildStartTime(context),
            BuildDuration(context),
            Normalize(context.Timezone),
            EventZoomSyncStatuses.Synced);

        await SaveAsync(eventId, sessionId, save, cancellationToken);
        return BuildStatus(context, save);
    }

    public async Task DeleteMeetingAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var context = await LoadContextAsync(eventId, sessionId, cancellationToken);
        var meetingId = ParseMeetingId(context);

        if (context.ActiveRegistrationCount > 0 && !IsTerminalStatus(context.EventStatus))
        {
            throw new EventZoomConflictException(
                "Zoom meeting cannot be deleted while the session has active registrations.");
        }

        try
        {
            await zoomClient.DeleteMeetingAsync(meetingId, cancellationToken);
        }
        catch (ZoomApiException exception) when (ZoomStatusCode(exception) == HttpStatusCode.NotFound)
        {
        }
        catch (Exception exception) when (IsZoomFailure(exception, cancellationToken))
        {
            var errorCode = ErrorCodeFrom(exception);
            await TrySaveFailureAsync(
                context,
                EventZoomSyncStatuses.Failed,
                errorCode,
                cancellationToken);
            LogSafeZoomFailure("delete", context, errorCode, ZoomStatusCode(exception));
            throw ToRemoteException(SafeFailureMessage("Zoom meeting deletion failed.", exception), exception);
        }

        var now = NowUtc();
        var save = new EventZoomMeetingSave(
            null,
            null,
            EventZoomSyncStatuses.NotSynced,
            now,
            null,
            now,
            null,
            null,
            null,
            null,
            null,
            JoinUrl: null,
            UpdateJoinUrl: true);

        await SaveAsync(eventId, sessionId, save, cancellationToken);
    }

    private async Task<EventZoomSessionContext> LoadContextAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
        => await store.GetZoomSessionContextAsync(eventId, sessionId, cancellationToken)
            ?? throw new EventNotFoundException($"Event {eventId} session {sessionId} was not found.");

    private async Task<bool> TryClaimAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await store.TryClaimZoomMeetingAsync(eventId, sessionId, NowUtc(), cancellationToken);
        }
        catch (Exception exception) when (IsPersistenceFailure(exception))
        {
            throw new EventZoomPersistenceException(
                "Could not claim Zoom meeting creation for this session.",
                exception);
        }
    }

    private async Task<EventZoomMeetingStatus> ReconcileExistingMeetingAsync(
        EventZoomSessionContext context,
        CancellationToken cancellationToken)
    {
        if (context.Meeting is null
            || !long.TryParse(
                context.Meeting.ZoomMeetingId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var meetingId)
            || meetingId <= 0)
        {
            throw new EventZoomConflictException(
                "Zoom meeting was created but local recovery data is incomplete. Automatic retry is blocked; admin recovery is required.");
        }

        ZoomMeetingDetails details;
        try
        {
            details = await zoomClient.GetMeetingAsync(meetingId, cancellationToken);
        }
        catch (Exception exception) when (IsZoomFailure(exception, cancellationToken))
        {
            if (ZoomStatusCode(exception) == HttpStatusCode.NotFound)
            {
                throw new EventZoomConflictException(
                    "The original Zoom meeting could not be found for recovery. Automatic retry is blocked; admin recovery is required.");
            }

            throw ToRemoteException("Zoom meeting recovery check failed.", exception);
        }

        var save = BuildSyncedSave(context, details, NowUtc());
        await SaveAsync(context.EventId, context.SessionId, save, cancellationToken);
        return BuildStatus(context, save);
    }

    private async Task SaveAsync(
        Guid eventId,
        Guid sessionId,
        EventZoomMeetingSave save,
        CancellationToken cancellationToken)
    {
        ValidateStatus(save.SyncStatus);
        try
        {
            await store.SaveZoomMeetingAsync(eventId, sessionId, save, cancellationToken);
        }
        catch (Exception exception) when (IsPersistenceFailure(exception))
        {
            throw new EventZoomPersistenceException(
                "Could not persist Zoom meeting state.",
                exception);
        }
    }

    private async Task TryMarkClaimPhaseAsync(
        EventZoomSessionContext context,
        string errorCode,
        CancellationToken cancellationToken)
    {
        var now = NowUtc();
        var save = new EventZoomMeetingSave(
            Normalize(context.Meeting?.ZoomMeetingId),
            Normalize(context.Meeting?.ZoomMeetingUuid),
            EventZoomSyncStatuses.Syncing,
            context.Meeting?.LastSyncedAtUtc,
            errorCode,
            now,
            context.Meeting?.Topic,
            context.Meeting?.StartTime,
            context.Meeting?.Duration,
            context.Meeting?.Timezone,
            context.Meeting?.ZoomStatus);
        try
        {
            await store.SaveZoomMeetingAsync(context.EventId, context.SessionId, save, cancellationToken);
        }
        catch (Exception exception) when (IsPersistenceFailure(exception))
        {
            throw new EventZoomPersistenceException(
                "Could not persist Zoom meeting claim state.",
                exception);
        }
    }

    private async Task TrySaveFailureAsync(
        EventZoomSessionContext context,
        string status,
        string? errorCode,
        CancellationToken cancellationToken)
    {
        ValidateStatus(status);
        var now = NowUtc();
        var meeting = context.Meeting;
        var save = new EventZoomMeetingSave(
            Normalize(meeting?.ZoomMeetingId),
            Normalize(meeting?.ZoomMeetingUuid),
            status,
            now,
            Truncate(errorCode, 64),
            now,
            meeting?.Topic,
            meeting?.StartTime,
            meeting?.Duration,
            meeting?.Timezone,
            meeting?.ZoomStatus);

        try
        {
            await store.SaveZoomMeetingAsync(
                context.EventId,
                context.SessionId,
                save,
                CancellationToken.None);
        }
        catch (Exception exception) when (IsPersistenceFailure(exception))
        {
        }
    }

    private async Task TryCompensateDeleteAsync(
        long meetingId,
        CancellationToken cancellationToken)
    {
        try
        {
            await zoomClient.DeleteMeetingAsync(meetingId, CancellationToken.None);
        }
        catch (ZoomApiException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static ZoomMeetingCreateRequest BuildCreateRequest(EventZoomSessionContext context)
        => new(
            BuildTopic(context),
            2,
            BuildStartTime(context),
            BuildDuration(context),
            Normalize(context.Timezone),
            BuildAgenda(context));

    private static ZoomMeetingUpdateRequest BuildUpdateRequest(EventZoomSessionContext context)
        => new()
        {
            Topic = BuildTopic(context),
            Type = 2,
            StartTime = BuildStartTime(context),
            Duration = BuildDuration(context),
            Timezone = Normalize(context.Timezone),
            Agenda = BuildAgenda(context)
        };

    private static EventZoomMeetingSave BuildSyncedSave(
        EventZoomSessionContext context,
        ZoomMeetingDetails details,
        DateTime now)
        => new(
            details.Id.ToString(CultureInfo.InvariantCulture),
            Normalize(details.Uuid) ?? Normalize(context.Meeting?.ZoomMeetingUuid),
            EventZoomSyncStatuses.Synced,
            now,
            null,
            now,
            Normalize(details.Topic) ?? BuildTopic(context),
            Normalize(details.StartTime) ?? BuildStartTime(context),
            details.Duration > 0 ? details.Duration : BuildDuration(context),
            Normalize(details.Timezone) ?? Normalize(context.Timezone),
            Normalize(details.Status) ?? EventZoomSyncStatuses.Synced,
            JoinUrl: EventJoinUrlValidator.NormalizeSafeJoinUrl(details.JoinUrl),
            UpdateJoinUrl: true);

    private static EventZoomMeetingStatus BuildStatus(
        EventZoomSessionContext context,
        EventZoomMeetingSave save)
        => new(
            context.EventId,
            context.SessionId,
            save.ZoomMeetingId,
            save.ZoomMeetingUuid,
            save.SyncStatus,
            save.LastSyncedAtUtc,
            save.LastSyncErrorCode,
            save.Topic,
            save.StartTime,
            save.Duration,
            save.Timezone,
            save.ZoomStatus);

    private static string BuildTopic(EventZoomSessionContext context)
    {
        var value = string.IsNullOrWhiteSpace(context.SessionTitle)
            ? context.EventTitle
            : context.SessionTitle;
        return Truncate(value.Trim(), 200) ?? "Trading Club session";
    }

    private static string BuildStartTime(EventZoomSessionContext context)
    {
        var utc = DateTime.SpecifyKind(context.SessionStartsAtUtc, DateTimeKind.Utc);
        DateTime local;
        try
        {
            local = string.IsNullOrWhiteSpace(context.Timezone)
                ? utc
                : TimeZoneInfo.ConvertTimeFromUtc(
                    utc,
                    TimeZoneInfo.FindSystemTimeZoneById(context.Timezone.Trim()));
        }
        catch (TimeZoneNotFoundException)
        {
            local = utc;
        }
        catch (InvalidTimeZoneException)
        {
            local = utc;
        }

        return local.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static int BuildDuration(EventZoomSessionContext context)
    {
        var minutes = (int)Math.Ceiling((context.SessionEndsAtUtc - context.SessionStartsAtUtc).TotalMinutes);
        return Math.Max(1, minutes);
    }

    private static string? BuildAgenda(EventZoomSessionContext context)
    {
        if (string.IsNullOrWhiteSpace(context.EventDescription))
        {
            return null;
        }

        return Truncate(context.EventDescription.Trim(), 2000);
    }

    private static long ParseMeetingId(EventZoomSessionContext context)
    {
        if (context.Meeting?.HasLocalLink != true
            || !long.TryParse(
                context.Meeting.ZoomMeetingId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var meetingId)
            || meetingId <= 0)
        {
            throw new EventNotFoundException("Zoom meeting is not linked to this session.");
        }

        return meetingId;
    }

    private static void EnsureSchedulable(EventZoomSessionContext context)
    {
        if (IsTerminalStatus(context.EventStatus))
        {
            throw new EventZoomConflictException(
                "Zoom meetings cannot be created or updated for cancelled or completed events.");
        }
    }

    private static bool IsTerminalStatus(string status)
        => string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase);

    private static void ValidateStatus(string status)
    {
        if (!EventZoomSyncStatuses.IsAllowed(status))
        {
            throw new EventZoomPersistenceException($"Zoom sync status '{status}' is not allowed.");
        }
    }

    private static bool IsZoomFailure(Exception exception, CancellationToken cancellationToken)
        => exception is ZoomApiException
            or ZoomConfigurationException
            or ZoomTokenException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private static bool IsUncertainCreateFailure(Exception exception, CancellationToken cancellationToken)
        => exception is ZoomApiTimeoutException
            or ZoomApiInvalidResponseException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private static bool IsUncertainOutcome(EventZoomMeetingStatus? meeting)
        => meeting is not null
            && !meeting.HasLocalLink
            && meeting.SyncStatus == EventZoomSyncStatuses.Syncing
            && (string.Equals(meeting.LastSyncErrorCode, ErrorRemoteCreateRequested, StringComparison.Ordinal)
                || string.Equals(meeting.LastSyncErrorCode, ErrorCreateOutcomeUnknown, StringComparison.Ordinal));

    private static bool CanRecoverExistingMeeting(EventZoomMeetingStatus? meeting)
        => meeting is not null
            && meeting.HasLocalLink
            && string.Equals(meeting.LastSyncErrorCode, ErrorPersistenceFailedRemoteCreated, StringComparison.Ordinal);

    private static bool IsPersistenceFailure(Exception exception)
        => exception is DbUpdateException or EventZoomPersistenceException;

    private static HttpStatusCode? ZoomStatusCode(Exception exception)
        => exception switch
        {
            ZoomApiException api => api.StatusCode,
            ZoomConfigurationException => HttpStatusCode.ServiceUnavailable,
            ZoomTokenException => HttpStatusCode.BadGateway,
            _ => null
        };

    private static string ErrorCodeFrom(Exception exception)
        => exception switch
        {
            ZoomConfigurationException => "zoom_not_configured",
            ZoomTokenException => "zoom_auth_failed",
            ZoomApiTimeoutException => "timeout",
            ZoomApiUnauthorizedException => "unauthorized",
            ZoomApiInvalidResponseException => "invalid_response",
            ZoomApiException api => Normalize(api.ErrorCode) ?? api.StatusCode switch
            {
                HttpStatusCode.Forbidden => "forbidden",
                HttpStatusCode.TooManyRequests => "rate_limited",
                _ => "zoom_api_error"
            },
            OperationCanceledException => "timeout",
            _ => "zoom_error"
        };

    private static string SafeFailureMessage(string fallback, Exception exception)
        => exception switch
        {
            ZoomConfigurationException => "Zoom integration is not configured.",
            ZoomTokenException => "Zoom authentication failed.",
            ZoomApiUnauthorizedException => "Zoom authentication was rejected.",
            ZoomApiException { StatusCode: HttpStatusCode.Forbidden } => "Zoom permission was denied.",
            ZoomApiException { StatusCode: HttpStatusCode.TooManyRequests } => "Zoom rate limit was reached. Please retry later.",
            _ => fallback
        };

    private void LogSafeZoomFailure(
        string operation,
        EventZoomSessionContext context,
        string errorCode,
        HttpStatusCode? statusCode)
    {
        logger?.LogWarning(
            "Zoom {Operation} failed for event {EventId} session {SessionId} with error code {ErrorCode} and status {StatusCode}.",
            operation,
            context.EventId,
            context.SessionId,
            errorCode,
            statusCode is null ? null : (int)statusCode.Value);
    }

    private static EventZoomRemoteException ToRemoteException(string message, Exception exception)
        => new(message, ZoomStatusCode(exception), ErrorCodeFrom(exception), exception);

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private static string? Truncate(string? value, int maxLength)
    {
        var normalized = Normalize(value);
        if (normalized is null)
        {
            return null;
        }

        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }

    private DateTime NowUtc() => timeProvider.GetUtcNow().UtcDateTime;
}

