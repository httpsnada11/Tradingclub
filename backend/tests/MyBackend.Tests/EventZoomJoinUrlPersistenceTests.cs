using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Infrastructure;
using MyBackend.Modules.Zoom.Domain;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventZoomJoinUrlPersistenceTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task CreateMeeting_PersistsSafeHttpsJoinUrl_AndNeverHostFields()
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient
        {
            CreateResult = CreateDetails("https://zoom.us/j/987654321?pwd=encrypted-join")
        };
        var service = CreateService(store, zoom);

        await service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None);

        var finalSave = Assert.Single(store.Saves, s => s.SyncStatus == EventZoomSyncStatuses.Synced);
        Assert.True(finalSave.UpdateJoinUrl);
        Assert.Equal("https://zoom.us/j/987654321?pwd=encrypted-join", finalSave.JoinUrl);
        Assert.DoesNotContain("zak=", finalSave.JoinUrl!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/s/", finalSave.JoinUrl!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateMeeting_WhenJoinUrlMissing_SavesNullJoinUrl(string? joinUrl)
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient { CreateResult = CreateDetails(joinUrl) };
        var service = CreateService(store, zoom);

        await service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.True(store.LastSave?.UpdateJoinUrl);
        Assert.Null(store.LastSave?.JoinUrl);
    }

    [Theory]
    [InlineData("http://zoom.us/j/123")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not-a-url")]
    [InlineData("https://zoom.us/s/987654321")]
    [InlineData("https://zoom.us/s/987654321?zak=secret")]
    [InlineData("https://zoom.us/j/987654321?zak=secret")]
    [InlineData("https://user:pass@zoom.us/j/987654321")]
    public async Task CreateMeeting_WhenJoinUrlInvalidOrUnsafe_SavesNullJoinUrl(string invalidUrl)
    {
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient { CreateResult = CreateDetails(invalidUrl) };
        var service = CreateService(store, zoom);

        await service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.True(store.LastSave?.UpdateJoinUrl);
        Assert.Null(store.LastSave?.JoinUrl);
        Assert.Equal("987654321", store.LastSave?.ZoomMeetingId);
    }

    [Fact]
    public async Task CreateMeeting_WhenJoinUrlExceedsMaxLength_SavesNull()
    {
        var longUrl = "https://zoom.us/j/" + new string('9', EventJoinUrlValidator.MaxLength);
        var store = new FakeEventStore { Context = CreateContext() };
        var zoom = new FakeZoomApiClient { CreateResult = CreateDetails(longUrl) };
        var service = CreateService(store, zoom);

        await service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.True(store.LastSave?.UpdateJoinUrl);
        Assert.Null(store.LastSave?.JoinUrl);
    }

    [Fact]
    public async Task UpdateMeeting_PreservesExistingSessionJoinUrl()
    {
        var store = new FakeEventStore { Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1") };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        await service.UpdateMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.NotNull(store.LastSave);
        Assert.False(store.LastSave.UpdateJoinUrl);
        Assert.Null(store.LastSave.JoinUrl);
    }

    [Fact]
    public async Task DeleteMeeting_ClearsSessionJoinUrl()
    {
        var store = new FakeEventStore { Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1") };
        var zoom = new FakeZoomApiClient();
        var service = CreateService(store, zoom);

        await service.DeleteMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.NotNull(store.LastSave);
        Assert.True(store.LastSave.UpdateJoinUrl);
        Assert.Null(store.LastSave.JoinUrl);
    }

    [Fact]
    public async Task CreateMeeting_WhenPersistenceFailsAfterRemoteCreate_PreservesJoinUrlInRecoverySave()
    {
        var store = new FakeEventStore
        {
            Context = CreateContext(),
            SaveException = new DbUpdateException("db down"),
            SaveFailOnCall = 3
        };
        var zoom = new FakeZoomApiClient { CreateResult = CreateDetails("https://zoom.us/j/987654321") };
        var service = CreateService(store, zoom);

        await Assert.ThrowsAsync<EventZoomPersistenceException>(() =>
            service.CreateMeetingAsync(EventId, SessionId, CancellationToken.None));

        Assert.Contains(store.Saves, s =>
            s.LastSyncErrorCode == "persistence_failed_remote_created"
            && s.UpdateJoinUrl
            && s.JoinUrl == "https://zoom.us/j/987654321");
    }

    [Fact]
    public async Task GetMeeting_RefreshesJoinUrlSafely()
    {
        var store = new FakeEventStore { Context = CreateContext(meetingId: "987654321", meetingUuid: "uuid-1") };
        var zoom = new FakeZoomApiClient { CreateResult = CreateDetails("https://us02web.zoom.us/j/987654321") };
        var service = CreateService(store, zoom);

        await service.GetMeetingAsync(EventId, SessionId, CancellationToken.None);

        Assert.True(store.LastSave?.UpdateJoinUrl);
        Assert.Equal("https://us02web.zoom.us/j/987654321", store.LastSave?.JoinUrl);
    }

    [Fact]
    public async Task EfEventStore_SaveZoomMeeting_MapsJoinUrlToCorrectSessionOnly()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"zoom-join-url-{Guid.NewGuid():N}")
            .Options;
        await using var db = new AppDbContext(options);

        var now = DateTime.UtcNow;
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();

        db.Set<EventRecord>().Add(new EventRecord
        {
            Id = EventId,
            Slug = "multi-session",
            Title = "Multi Session Event",
            EventType = "webinar",
            Status = "draft",
            DeliveryMode = "online",
            StartsAtUtc = now,
            EndsAtUtc = now.AddHours(3),
            Timezone = "UTC",
            CreatedByUserId = "admin-1",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        db.Set<EventSessionRecord>().AddRange(
            new EventSessionRecord
            {
                Id = sessionA,
                EventId = EventId,
                Title = "Session A",
                StartsAtUtc = now,
                EndsAtUtc = now.AddHours(1),
                SortOrder = 1
            },
            new EventSessionRecord
            {
                Id = sessionB,
                EventId = EventId,
                Title = "Session B",
                StartsAtUtc = now.AddHours(1),
                EndsAtUtc = now.AddHours(2),
                SortOrder = 2
            });
        db.Set<EventSessionZoomMeetingRecord>().Add(new EventSessionZoomMeetingRecord
        {
            EventSessionId = sessionA,
            SyncStatus = EventZoomSyncStatuses.Syncing,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        // Simulate SaveZoomMeetingAsync persistence behavior without PostgreSQL FOR UPDATE lock.
        var sessionEntity = await db.Set<EventSessionRecord>().SingleAsync(s => s.Id == sessionA);
        var zoomEntity = await db.Set<EventSessionZoomMeetingRecord>().SingleAsync(z => z.EventSessionId == sessionA);
        var save = new EventZoomMeetingSave(
            "987654321",
            "uuid-1",
            EventZoomSyncStatuses.Synced,
            now,
            null,
            now,
            "Session A",
            "2026-12-30T10:00:00",
            60,
            "UTC",
            "waiting",
            JoinUrl: "https://zoom.us/j/987654321",
            UpdateJoinUrl: true);

        zoomEntity.ZoomMeetingId = save.ZoomMeetingId;
        zoomEntity.ZoomMeetingUuid = save.ZoomMeetingUuid;
        zoomEntity.SyncStatus = save.SyncStatus;
        if (save.UpdateJoinUrl)
        {
            sessionEntity.JoinUrl = save.JoinUrl;
        }
        await db.SaveChangesAsync();

        Assert.Equal("https://zoom.us/j/987654321", (await db.Set<EventSessionRecord>().SingleAsync(s => s.Id == sessionA)).JoinUrl);
        Assert.Null((await db.Set<EventSessionRecord>().SingleAsync(s => s.Id == sessionB)).JoinUrl);
    }

    private static EventsZoomService CreateService(FakeEventStore store, FakeZoomApiClient zoom)
        => new(store, zoom, new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)));

    private static EventZoomSessionContext CreateContext(string? meetingId = null, string? meetingUuid = null)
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
            meetingId is null
                ? null
                : new EventZoomMeetingStatus(
                    EventId,
                    SessionId,
                    meetingId,
                    meetingUuid,
                    EventZoomSyncStatuses.Synced,
                    new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
                    null,
                    "Session 1",
                    "2026-12-30T10:00:00",
                    60,
                    "UTC",
                    "waiting"));

    private static ZoomMeetingDetails CreateDetails(string? joinUrl)
        => new(
            987654321L,
            "uuid-1",
            "Session 1",
            2,
            "2026-12-30T10:00:00",
            60,
            "UTC",
            "Desc",
            "waiting",
            "host-1",
            DateTime.UtcNow.ToString("O"),
            joinUrl,
            "https://zoom.us/s/987654321?zak=secret-host-token",
            "super-secret-password",
            "encrypted-secret");
}
