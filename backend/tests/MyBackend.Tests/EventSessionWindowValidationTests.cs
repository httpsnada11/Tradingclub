using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventSessionWindowValidationTests
{
    private static readonly DateTime EventStart = new(2026, 12, 30, 12, 20, 0, DateTimeKind.Utc);
    private static readonly DateTime EventEnd = new(2026, 12, 30, 13, 20, 0, DateTimeKind.Utc);
    private static readonly Guid Session1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Session2 = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Session3 = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void UpdateEvent_ShrinkingPastUnbookedSession_IsRejectedIdentifyingSession()
    {
        var unbookedSessions = new[]
        {
            new EventValidation.EventSessionWindow(
                Session1,
                "Unbooked Session",
                EventStart,
                EventEnd)
        };

        // Shrink event end by 10 minutes past the unbooked session end.
        var errors = EventValidation.ValidateSessionsWithinEventWindow(
            EventStart,
            EventEnd.AddMinutes(-10),
            unbookedSessions);

        var message = Assert.Single(errors["sessions"]);
        Assert.Contains("Unbooked Session", message);
        Assert.Contains(Session1.ToString(), message);
        Assert.Contains("outside the event time window", message);
    }

    [Fact]
    public void UpdateEvent_ShrinkingPastSessionStart_IsRejectedIdentifyingSession()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionWindow(
                Session1,
                "Early Session",
                EventStart,
                EventStart.AddMinutes(20))
        };

        // Move event start 5 minutes later than the session start.
        var errors = EventValidation.ValidateSessionsWithinEventWindow(
            EventStart.AddMinutes(5),
            EventEnd,
            sessions);

        var message = Assert.Single(errors["sessions"]);
        Assert.Contains("Early Session", message);
        Assert.Contains(Session1.ToString(), message);
    }

    [Fact]
    public void UpdateEvent_AllSessionsInsideOrMatchingBoundaries_IsAllowed()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionWindow(Session1, "S1", EventStart, EventStart.AddMinutes(20)),
            new EventValidation.EventSessionWindow(Session2, "S2", EventStart.AddMinutes(20), EventStart.AddMinutes(40)),
            new EventValidation.EventSessionWindow(Session3, "S3", EventStart.AddMinutes(40), EventEnd)
        };

        var errors = EventValidation.ValidateSessionsWithinEventWindow(EventStart, EventEnd, sessions);

        Assert.Empty(errors);
    }

    [Fact]
    public void PublishValidation_OutOfRangeSessionOnOfflineEvent_IsRejected()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionWindow(Session1, "Out Of Range", EventStart.AddMinutes(-1), EventEnd)
        };

        var errors = EventValidation.ValidateSessionsWithinEventWindow(EventStart, EventEnd, sessions);
        Assert.Contains("sessions", errors.Keys);
        Assert.Contains("Out Of Range", Assert.Single(errors["sessions"]));
    }

    [Fact]
    public void PublishValidation_CombinesWindowAndZoomErrorsWithoutOverwriting()
    {
        var windowErrors = EventValidation.ValidateSessionsWithinEventWindow(
            EventStart,
            EventEnd,
            [new EventValidation.EventSessionWindow(Session1, "Bad Window", EventStart, EventEnd.AddMinutes(15))]);

        var zoomErrors = EventValidation.ValidatePublishZoomReadiness(
            EventDeliveryMode.Online,
            [new EventValidation.EventSessionZoomReadiness(Session1, "Bad Window", null, null, null)]);

        EventValidation.MergeErrors(windowErrors, zoomErrors);

        Assert.Contains("sessions", windowErrors.Keys);
        Assert.Contains("zoom", windowErrors.Keys);
        Assert.Contains("outside the event time window", Assert.Single(windowErrors["sessions"]));
        Assert.Contains("missing a linked Zoom meeting", Assert.Single(windowErrors["zoom"]));
    }

    [Fact]
    public void MultipleInvalidSessions_ReportsEveryInvalidSession()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionWindow(Session1, "Too Early", EventStart.AddMinutes(-5), EventStart.AddMinutes(10)),
            new EventValidation.EventSessionWindow(Session2, "Valid", EventStart.AddMinutes(10), EventStart.AddMinutes(30)),
            new EventValidation.EventSessionWindow(Session3, "Too Late", EventStart.AddMinutes(30), EventEnd.AddMinutes(5))
        };

        var errors = EventValidation.ValidateSessionsWithinEventWindow(EventStart, EventEnd, sessions);

        Assert.Equal(2, errors["sessions"].Length);
        Assert.Contains(errors["sessions"], m => m.Contains("Too Early"));
        Assert.Contains(errors["sessions"], m => m.Contains("Too Late"));
    }

    [Fact]
    public void SessionWithEndBeforeStart_AndOutsideWindow_ReportsBothWithoutOverwriting()
    {
        var request = new UpsertEventSessionRequest
        {
            Title = "Inverted Out Of Window",
            StartsAtUtc = new DateTimeOffset(EventEnd.AddMinutes(10), TimeSpan.Zero),
            EndsAtUtc = new DateTimeOffset(EventStart.AddMinutes(-10), TimeSpan.Zero),
            SortOrder = 1
        };

        var errors = EventValidation.ValidateSession(
            request,
            new DateTimeOffset(EventStart, TimeSpan.Zero),
            new DateTimeOffset(EventEnd, TimeSpan.Zero));

        Assert.Equal(2, errors["range"].Length);
        Assert.Contains("endsAtUtc must be after startsAtUtc.", errors["range"]);
        Assert.Contains("session must be within the event time window.", errors["range"]);
    }

    [Fact]
    public void ValidateSessionsWithinEventWindow_InvertedSession_ReportsError()
    {
        var errors = EventValidation.ValidateSessionsWithinEventWindow(
            EventStart,
            EventEnd,
            [new EventValidation.EventSessionWindow(Session1, "Inverted", EventStart.AddMinutes(30), EventStart.AddMinutes(10))]);

        Assert.Contains("must end after it starts", Assert.Single(errors["sessions"]));
    }

    [Fact]
    public void EventsValidationException_MapsThroughEventEndpointErrors()
    {
        var errors = EventValidation.ValidateSessionsWithinEventWindow(
            EventStart,
            EventEnd,
            [new EventValidation.EventSessionWindow(Session1, "Bad", EventStart.AddMinutes(-1), EventEnd)]);

        var ex = new EventsValidationException(errors);
        Assert.True(EventEndpointErrors.IsKnown(ex));
        Assert.NotNull(EventEndpointErrors.ToProblem(ex));
    }

    [Fact]
    public void MergeErrors_AppendsMessagesUnderSameKeyWithoutDuplicates()
    {
        var target = new Dictionary<string, string[]> { ["sessions"] = ["Error A"] };
        var source = new Dictionary<string, string[]> { ["sessions"] = ["Error A", "Error B"] };

        EventValidation.MergeErrors(target, source);

        Assert.Equal(["Error A", "Error B"], target["sessions"]);
    }
}
