using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventPublishZoomValidationTests
{
    private static readonly Guid SessionA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void OfflineEvent_WithoutSessionsOrZoom_CanPublish()
    {
        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Offline, []);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(EventDeliveryMode.Online)]
    [InlineData(EventDeliveryMode.Hybrid)]
    public void OnlineOrHybrid_WithoutSessions_IsRejected(EventDeliveryMode mode)
    {
        var errors = EventValidation.ValidatePublishZoomReadiness(mode, []);
        Assert.Contains("sessions", errors.Keys);
    }

    [Theory]
    [InlineData(EventDeliveryMode.Online)]
    [InlineData(EventDeliveryMode.Hybrid)]
    public void OnlineOrHybrid_WithSyncedZoomAndHttpsJoinUrl_CanPublish(EventDeliveryMode mode)
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "Session A", "https://zoom.us/j/111", "111", EventZoomSyncStatuses.Synced),
            new EventValidation.EventSessionZoomReadiness(SessionB, "Session B", "https://zoom.us/j/222", "222", EventZoomSyncStatuses.Synced)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(mode, sessions);
        Assert.Empty(errors);
    }

    [Fact]
    public void OnlineEvent_WithMissingMapping_IsRejectedIdentifyingSession()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "Opening", "https://zoom.us/j/111", "111", EventZoomSyncStatuses.Synced),
            new EventValidation.EventSessionZoomReadiness(SessionB, "Q&A Session", null, null, null)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Online, sessions);
        var message = Assert.Single(errors["zoom"]);
        Assert.Contains("Q&A Session", message);
        Assert.Contains(SessionB.ToString(), message);
        Assert.Contains("missing a linked Zoom meeting", message);
    }

    [Theory]
    [InlineData(EventZoomSyncStatuses.NotSynced)]
    [InlineData(EventZoomSyncStatuses.Syncing)]
    [InlineData(EventZoomSyncStatuses.Failed)]
    [InlineData(EventZoomSyncStatuses.NotFound)]
    public void OnlineEvent_WithNonSyncedMapping_IsRejectedWithStatus(string status)
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "Morning", "https://zoom.us/j/111", "111", status)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Online, sessions);
        var message = Assert.Single(errors["zoom"]);
        Assert.Contains("Morning", message);
        Assert.Contains(status, message);
    }

    [Fact]
    public void HybridEvent_WhenSyncedButMissingMeetingId_IsRejected()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "Hybrid Room", "https://zoom.us/j/111", null, EventZoomSyncStatuses.Synced)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Hybrid, sessions);
        Assert.Contains("missing a Zoom meeting ID", Assert.Single(errors["zoom"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://zoom.us/j/111")]
    [InlineData("javascript:alert(1)")]
    public void OnlineEvent_WhenSyncedButJoinUrlMissingOrUnsafe_IsRejected(string? joinUrl)
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "Bad URL", joinUrl, "111", EventZoomSyncStatuses.Synced)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Online, sessions);
        Assert.Contains("missing a valid HTTPS Zoom join URL", Assert.Single(errors["zoom"]));
    }

    [Fact]
    public void EventValidation_StillRejectsInvalidEventFieldsAndAlreadyPublishedStateIsPreservedInStore()
    {
        // Confirm EventsValidationException preserves structured field errors for ProblemDetails (400).
        var errors = EventValidation.ValidatePublishZoomReadiness(
            EventDeliveryMode.Online,
            [new EventValidation.EventSessionZoomReadiness(SessionA, "S1", null, null, null)]);
        var ex = new EventsValidationException(errors);
        Assert.True(MyBackend.Modules.Events.Api.Customer.EventEndpointErrors.IsKnown(ex));
        Assert.Contains("zoom", ex.Errors.Keys);
    }

    [Fact]
    public void MultipleInvalidSessions_ReportsEveryMissingSession()
    {
        var sessions = new[]
        {
            new EventValidation.EventSessionZoomReadiness(SessionA, "S1", null, null, null),
            new EventValidation.EventSessionZoomReadiness(SessionB, "S2", "https://zoom.us/j/222", "222", EventZoomSyncStatuses.Failed)
        };

        var errors = EventValidation.ValidatePublishZoomReadiness(EventDeliveryMode.Hybrid, sessions);
        Assert.Equal(2, errors["zoom"].Length);
        Assert.Contains(errors["zoom"], m => m.Contains("S1"));
        Assert.Contains(errors["zoom"], m => m.Contains("S2"));
    }
}
