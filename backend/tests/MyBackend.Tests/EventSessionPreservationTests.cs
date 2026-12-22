using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;
using Xunit;

namespace MyBackend.Tests;

public sealed class EventSessionPreservationTests
{
    private static readonly Guid EventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset EventStart = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EventEnd = new(2026, 12, 30, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateSession_TitleOnly_PreservesSortOrderAndLeavesJoinUrlNullForAtomicPreserve()
    {
        var existing = CreateSession(hostName: "Host A", joinUrl: "https://zoom.us/j/987654321", sortOrder: 3);
        var store = new RecordingEventStore(CreateDetails(existing));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        await service.UpdateSessionAsync(
            EventId,
            SessionId,
            new UpsertEventSessionRequest
            {
                Title = "Renamed Session",
                StartsAtUtc = existing.StartsAtUtc,
                EndsAtUtc = existing.EndsAtUtc,
                SortOrder = null,
                JoinUrl = null,
                HostName = null
            },
            CancellationToken.None);

        Assert.NotNull(store.LastUpdateCommand);
        var cmd = store.LastUpdateCommand!;
        Assert.Equal("Renamed Session", cmd.Title);
        Assert.Equal(3, cmd.SortOrder);
        Assert.Null(cmd.JoinUrl);
        Assert.Null(cmd.HostName);
    }

    [Fact]
    public async Task UpdateSession_ScheduleChange_PreservesSortOrderAndDoesNotOverwriteJoinUrl()
    {
        var existing = CreateSession(hostName: "Coach", joinUrl: "https://zoom.us/j/555555", sortOrder: 5);
        var store = new RecordingEventStore(CreateDetails(existing));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        var newStart = EventStart.AddHours(1);
        var newEnd = EventStart.AddHours(2);

        await service.UpdateSessionAsync(
            EventId,
            SessionId,
            new UpsertEventSessionRequest
            {
                Title = existing.Title,
                StartsAtUtc = newStart,
                EndsAtUtc = newEnd
            },
            CancellationToken.None);

        Assert.NotNull(store.LastUpdateCommand);
        var cmd = store.LastUpdateCommand!;
        Assert.Equal(newStart, cmd.StartsAtUtc);
        Assert.Equal(newEnd, cmd.EndsAtUtc);
        Assert.Equal(5, cmd.SortOrder);
        Assert.Null(cmd.JoinUrl);
        Assert.Null(cmd.HostName);
    }

    [Fact]
    public async Task UpdateSession_WithoutZoomUrl_SucceedsAndPreservesSortOrder()
    {
        var existing = CreateSession(hostName: null, joinUrl: null, sortOrder: 2);
        var store = new RecordingEventStore(CreateDetails(existing));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        var result = await service.UpdateSessionAsync(
            EventId,
            SessionId,
            new UpsertEventSessionRequest
            {
                Title = "Updated Offline",
                StartsAtUtc = existing.StartsAtUtc,
                EndsAtUtc = existing.EndsAtUtc
            },
            CancellationToken.None);

        Assert.Equal("Updated Offline", result.Title);
        Assert.Equal(2, result.SortOrder);
        Assert.Null(result.JoinUrl);
    }

    [Fact]
    public async Task AddSession_WithoutSortOrder_KeepsDefaultZero()
    {
        var existing = CreateSession(hostName: null, joinUrl: null, sortOrder: 4);
        var store = new RecordingEventStore(CreateDetails(existing));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        await service.AddSessionAsync(
            EventId,
            new UpsertEventSessionRequest
            {
                Title = "New Session",
                StartsAtUtc = EventStart,
                EndsAtUtc = EventStart.AddHours(1)
            },
            CancellationToken.None);

        Assert.NotNull(store.LastAddCommand);
        var cmd = store.LastAddCommand!;
        Assert.Equal(0, cmd.SortOrder);
    }

    [Fact]
    public async Task UpdateSession_WithExplicitSortOrderAndJoinUrl_UsesExplicitValues()
    {
        var existing = CreateSession(hostName: "Old Host", joinUrl: "https://zoom.us/j/111", sortOrder: 1);
        var store = new RecordingEventStore(CreateDetails(existing));
        var service = new EventsService(store, new FixedTimeProvider(EventStart.AddDays(-1)));

        await service.UpdateSessionAsync(
            EventId,
            SessionId,
            new UpsertEventSessionRequest
            {
                Title = "Explicit Update",
                StartsAtUtc = existing.StartsAtUtc,
                EndsAtUtc = existing.EndsAtUtc,
                HostName = "New Host",
                JoinUrl = "https://zoom.us/j/222",
                SortOrder = 7
            },
            CancellationToken.None);

        Assert.NotNull(store.LastUpdateCommand);
        var cmd = store.LastUpdateCommand!;
        Assert.Equal("New Host", cmd.HostName);
        Assert.Equal("https://zoom.us/j/222", cmd.JoinUrl);
        Assert.Equal(7, cmd.SortOrder);
    }

    private static EventSession CreateSession(string? hostName, string? joinUrl, int sortOrder)
        => new(SessionId, EventId, "Session 1", EventStart, EventStart.AddHours(1), hostName, joinUrl, sortOrder);

    private static EventDetails CreateDetails(EventSession session)
        => new(
            new EventRecordModel(
                EventId,
                "ux-01-event",
                "UX-01 Event",
                null,
                EventType.Webinar,
                EventStatus.Draft,
                EventDeliveryMode.Online,
                EventStart,
                EventEnd,
                "UTC",
                null,
                null,
                20,
                false,
                null,
                "admin-1",
                EventStart.AddDays(-1),
                EventStart.AddDays(-1)),
            [session]);

    private sealed class RecordingEventStore(EventDetails details) : IEventStore
    {
        public EventSessionCommand? LastAddCommand { get; private set; }
        public EventSessionCommand? LastUpdateCommand { get; private set; }

        public Task<EventDetails?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult<EventDetails?>(details);

        public Task<EventSession?> AddSessionAsync(EventSessionCommand command, CancellationToken cancellationToken)
        {
            LastAddCommand = command;
            return Task.FromResult<EventSession?>(new EventSession(
                Guid.NewGuid(), command.EventId, command.Title, command.StartsAtUtc, command.EndsAtUtc, command.HostName, command.JoinUrl, command.SortOrder));
        }

        public Task<IReadOnlyList<EventSession>?> BulkAddSessionsAsync(Guid eventId, IReadOnlyList<EventSessionCommand> commands, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task<EventSession?> UpdateSessionAsync(EventSessionCommand command, CancellationToken cancellationToken)
        {
            LastUpdateCommand = command;
            var current = details.Sessions.Single(s => s.Id == command.SessionId);
            // Mirrors EfEventStore.UpdateSessionAsync atomic preserve semantics.
            return Task.FromResult<EventSession?>(current with
            {
                Title = command.Title.Trim(),
                StartsAtUtc = command.StartsAtUtc,
                EndsAtUtc = command.EndsAtUtc,
                HostName = command.HostName ?? current.HostName,
                JoinUrl = command.JoinUrl ?? current.JoinUrl,
                SortOrder = command.SortOrder
            });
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
        public Task<bool> DeleteSessionAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<PagedResult<EventRegistrant>> ListRegistrationsAsync(Guid eventId, EventRegistrationStatus? status, EventAttendanceStatus? attendanceStatus, int page, int pageSize, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventRegistrationModel?> UpdateAttendanceAsync(Guid eventId, Guid registrationId, EventAttendanceStatus attendanceStatus, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<EventZoomSessionContext?> GetZoomSessionContextAsync(Guid eventId, Guid sessionId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> TryClaimZoomMeetingAsync(Guid eventId, Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task SaveZoomMeetingAsync(Guid eventId, Guid sessionId, EventZoomMeetingSave save, CancellationToken cancellationToken) => throw new NotImplementedException();
    }
}
