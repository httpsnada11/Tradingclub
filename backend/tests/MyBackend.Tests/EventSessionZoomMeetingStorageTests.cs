using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using MyBackend.Data;
using MyBackend.Modules.Events.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventSessionZoomMeetingStorageTests
{
    [Fact]
    public void ZoomMetadata_HasOneToOneRelationshipWithSession()
    {
        using var dbContext = CreateContext();
        var zoomType = dbContext.Model.FindEntityType(typeof(EventSessionZoomMeetingRecord))!;
        var primaryKey = zoomType.FindPrimaryKey()!;

        Assert.Equal(
            nameof(EventSessionZoomMeetingRecord.EventSessionId),
            Assert.Single(primaryKey.Properties).Name);

        var foreignKey = Assert.Single(zoomType.GetForeignKeys());
        Assert.Equal(typeof(EventSessionRecord), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
        Assert.NotNull(
            dbContext.Model.FindEntityType(typeof(EventSessionRecord))!
                .FindNavigation(nameof(EventSessionRecord.ZoomMeeting)));
    }

    [Fact]
    public async Task DuplicateSessionReferences_AreRejected()
    {
        using var dbContext = CreateContext();
        var eventId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        AddEventWithSession(dbContext, eventId, sessionId);
        await dbContext.SaveChangesAsync();

        dbContext.Set<EventSessionZoomMeetingRecord>().Add(CreateZoomRecord(sessionId, "meeting-1", "uuid-1"));
        await dbContext.SaveChangesAsync();

        Assert.Throws<InvalidOperationException>(() =>
            dbContext.Set<EventSessionZoomMeetingRecord>().Add(
                CreateZoomRecord(sessionId, "meeting-2", "uuid-2")));
    }

    [Fact]
    public void DuplicateNonNullMeetingIds_AreRejectedByUniqueIndexes()
    {
        using var dbContext = CreateContext();
        var zoomType = dbContext.Model.FindEntityType(typeof(EventSessionZoomMeetingRecord))!;

        var meetingIdIndex = Assert.Single(
            zoomType.GetIndexes(),
            index => Assert.Single(index.Properties).Name == nameof(EventSessionZoomMeetingRecord.ZoomMeetingId));
        Assert.True(meetingIdIndex.IsUnique);
        Assert.Equal(
            "\"zoom_meeting_id\" IS NOT NULL AND \"zoom_meeting_id\" <> ''",
            meetingIdIndex.GetFilter());

        var meetingUuidIndex = Assert.Single(
            zoomType.GetIndexes(),
            index => Assert.Single(index.Properties).Name == nameof(EventSessionZoomMeetingRecord.ZoomMeetingUuid));
        Assert.True(meetingUuidIndex.IsUnique);
        Assert.Equal(
            "\"zoom_meeting_uuid\" IS NOT NULL AND \"zoom_meeting_uuid\" <> ''",
            meetingUuidIndex.GetFilter());
    }

    [Fact]
    public void EmptyMeetingValues_AreRejectedByCheckConstraints()
    {
        using var dbContext = CreateContext();
        var designModel = dbContext.GetService<IDesignTimeModel>().Model;
        var zoomType = designModel.FindEntityType(typeof(EventSessionZoomMeetingRecord))!;
        var constraintNames = zoomType.GetCheckConstraints().Select(constraint => constraint.Name).ToList();

        Assert.Contains("CK_esz_meeting_id_not_empty", constraintNames);
        Assert.Contains("CK_esz_meeting_uuid_not_empty", constraintNames);
    }

    [Fact]
    public async Task NullableMeetingIds_AreSupported()
    {
        using var dbContext = CreateContext();
        var eventId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        AddEventWithSession(dbContext, eventId, sessionId);
        await dbContext.SaveChangesAsync();

        dbContext.Set<EventSessionZoomMeetingRecord>().Add(CreateZoomRecord(sessionId, null, null));
        await dbContext.SaveChangesAsync();

        var stored = await dbContext.Set<EventSessionZoomMeetingRecord>().SingleAsync();
        Assert.Null(stored.ZoomMeetingId);
        Assert.Null(stored.ZoomMeetingUuid);
        Assert.Equal("not_synced", stored.SyncStatus);
    }

    [Fact]
    public async Task SessionDeletion_CascadesToZoomMetadata()
    {
        using var dbContext = CreateContext();
        var eventId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        AddEventWithSession(dbContext, eventId, sessionId);
        await dbContext.SaveChangesAsync();

        dbContext.Set<EventSessionZoomMeetingRecord>().Add(CreateZoomRecord(sessionId, "meeting-1", "uuid-1"));
        await dbContext.SaveChangesAsync();

        var session = await dbContext.Set<EventSessionRecord>().SingleAsync();
        dbContext.Set<EventSessionRecord>().Remove(session);
        await dbContext.SaveChangesAsync();

        Assert.Empty(await dbContext.Set<EventSessionZoomMeetingRecord>().ToListAsync());
    }

    [Fact]
    public async Task ExistingEventsAndRegistrations_RemainUnaffected()
    {
        using var dbContext = CreateContext();
        var eventId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        AddEventWithSession(dbContext, eventId, sessionId, "legacy-meeting-id");
        await dbContext.SaveChangesAsync();

        dbContext.Set<EventRegistrationRecord>().Add(new EventRegistrationRecord
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            EventSessionId = sessionId,
            UserId = "user-1",
            Status = "registered",
            AttendanceStatus = "pending",
            Source = "web",
            RegisteredAtUtc = DateTime.UtcNow,
        });
        await dbContext.SaveChangesAsync();

        Assert.Equal("legacy-meeting-id", (await dbContext.Set<EventRecord>().SingleAsync()).ZoomMeetingId);
        Assert.Equal("registered", (await dbContext.Set<EventRegistrationRecord>().SingleAsync()).Status);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"event-session-zoom-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private static void AddEventWithSession(
        AppDbContext dbContext,
        Guid eventId,
        Guid sessionId,
        string? legacyZoomMeetingId = null)
    {
        var now = DateTime.UtcNow;

        dbContext.Set<EventRecord>().Add(new EventRecord
        {
            Id = eventId,
            Slug = $"event-{eventId:N}",
            Title = "Event",
            EventType = "live",
            Status = "published",
            DeliveryMode = "online",
            StartsAtUtc = now,
            EndsAtUtc = now.AddHours(1),
            Timezone = "UTC",
            RecordingEnabled = false,
            ZoomMeetingId = legacyZoomMeetingId,
            CreatedByUserId = "admin-1",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        });

        dbContext.Set<EventSessionRecord>().Add(new EventSessionRecord
        {
            Id = sessionId,
            EventId = eventId,
            Title = "Session",
            StartsAtUtc = now,
            EndsAtUtc = now.AddHours(1),
            SortOrder = 0,
        });
    }

    private static EventSessionZoomMeetingRecord CreateZoomRecord(
        Guid sessionId,
        string? meetingId,
        string? meetingUuid)
    {
        var now = DateTime.UtcNow;
        return new EventSessionZoomMeetingRecord
        {
            EventSessionId = sessionId,
            ZoomMeetingId = meetingId,
            ZoomMeetingUuid = meetingUuid,
            SyncStatus = "not_synced",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
    }
}
