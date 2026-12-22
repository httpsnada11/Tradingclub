using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;
using Npgsql;

namespace MyBackend.Modules.Events.Infrastructure;

public sealed class EfEventStore(AppDbContext dbContext) : IEventStore
{
    private const int DefaultPage = 1;
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const string StatusRegistered = "registered";
    private const string StatusCancelled = "cancelled";

    private static readonly IReadOnlySet<string> IanaFixedNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "CET",
        "CST6CDT",
        "EET",
        "EST",
        "EST5EDT",
        "Factory",
        "GMT",
        "GMT0",
        "Greenwich",
        "HST",
        "MET",
        "MST",
        "MST7MDT",
        "PST8PDT",
        "UCT",
        "UTC",
        "Universal",
        "WET",
        "Zulu"
    };

    public async Task<PagedResult<EventListItem>> ListPublishedAsync(
        DateTimeOffset nowUtc,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        EventType? type,
        bool upcomingOnly,
        string sort,
        int page,
        int pageSize,
        string? currentUserId,
        CancellationToken cancellationToken)
    {
        var (safePage, safePageSize) = NormalizePaging(page, pageSize);
        var query = dbContext.Set<EventRecord>()
            .AsNoTracking()
            .Where(e => e.Status == "published");

        if (fromUtc.HasValue)
        {
            var from = fromUtc.Value.UtcDateTime;
            query = query.Where(e => e.StartsAtUtc >= from);
        }

        if (toUtc.HasValue)
        {
            var to = toUtc.Value.UtcDateTime;
            query = query.Where(e => e.StartsAtUtc <= to);
        }

        if (upcomingOnly)
        {
            var now = nowUtc.UtcDateTime;
            query = query.Where(e => e.StartsAtUtc > now);
        }

        if (type.HasValue)
        {
            var eventType = ToWire(type.Value);
            query = query.Where(e => e.EventType == eventType);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var events = await ApplyEventSort(query, sort)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        var eventIds = events.Select(e => e.Id).ToList();
        var counts = await GetRegisteredCountsAsync(eventIds, cancellationToken);
        var currentRegistrations = await GetCurrentRegistrationsAsync(eventIds, currentUserId, cancellationToken);

        var items = events
            .Select(e =>
            {
                var registeredCount = counts.GetValueOrDefault(e.Id);
                return new EventListItem(
                    ToModel(e),
                    registeredCount,
                    AvailableSeats(e.CapacityNullable, registeredCount),
                    currentRegistrations.GetValueOrDefault(e.Id));
            })
            .ToList();

        return new PagedResult<EventListItem>(items, safePage, safePageSize, totalCount);
    }

    public async Task<EventDetails?> GetPublishedBySlugAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.Set<EventRecord>()
            .AsNoTracking()
            .Include(e => e.Sessions)
            .SingleOrDefaultAsync(e => e.Slug == slug && e.Status == "published", cancellationToken);

        return entity is null ? null : ToDetails(entity);
    }

    public async Task<EventRegistrationModel?> GetRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.Set<EventRegistrationRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId, cancellationToken);

        return entity is null ? null : ToModel(entity);
    }

    public Task<int> CountActiveRegistrationsAsync(
        Guid eventId,
        CancellationToken cancellationToken)
        => dbContext.Set<EventRegistrationRecord>()
            .AsNoTracking()
            .CountAsync(r => r.EventId == eventId && r.Status == StatusRegistered, cancellationToken);

    public async Task<EventRegistrationModel> RegisterAsync(
        RegistrationCreateCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(command.EventId, cancellationToken)
                ?? throw new EventNotFoundException("Event was not found.");

            if (evt.Status != "published")
                throw new EventConflictException("Event is not open for registration.");

            if (evt.StartsAtUtc <= command.NowUtc.UtcDateTime)
                throw new EventConflictException("Event has already started.");

            if (evt.RecordingEnabled && !command.RecordingConsent)
                throw new EventConflictException("Recording consent is required for this event.");

            if (command.EventSessionId.HasValue)
            {
                var sessionExists = await dbContext.Set<EventSessionRecord>()
                    .AsNoTracking()
                    .AnyAsync(
                        s => s.Id == command.EventSessionId.Value && s.EventId == command.EventId,
                        cancellationToken);

                if (!sessionExists)
                    throw new EventConflictException("The selected session does not belong to this event.");
            }

            var duplicateExists = await dbContext.Set<EventRegistrationRecord>()
                .AsNoTracking()
                .AnyAsync(
                    r => r.EventId == command.EventId && r.UserId == command.UserId,
                    cancellationToken);

            if (duplicateExists)
                throw new EventConflictException("User is already registered for this event.");

            var registeredCount = await CountActiveRegistrationsAsync(command.EventId, cancellationToken);
            if (evt.CapacityNullable.HasValue && registeredCount >= evt.CapacityNullable.Value)
                throw new EventConflictException("Event is full.");

            var registration = new EventRegistrationRecord
            {
                Id = Guid.NewGuid(),
                EventId = command.EventId,
                EventSessionId = command.EventSessionId,
                UserId = command.UserId,
                Status = StatusRegistered,
                AttendanceStatus = "pending",
                RecordingConsentAtUtc = evt.RecordingEnabled && command.RecordingConsent ? command.NowUtc.UtcDateTime : null,
                Source = NormalizeSource(command.Source),
                RegisteredAtUtc = command.NowUtc.UtcDateTime,
                CancelledAtUtc = null
            };

            dbContext.Set<EventRegistrationRecord>().Add(registration);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(registration);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventRegistrationModel?> CancelRegistrationAsync(
        RegistrationCancelCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(command.EventId, cancellationToken);
            if (evt is null)
                return null;

            var registration = await LockRegistrationAsync(command.EventId, command.UserId, cancellationToken);
            if (registration is null)
                return null;

            if (registration.Status != StatusRegistered)
                return null;

            if (evt.Status != "published" || evt.StartsAtUtc <= command.NowUtc.UtcDateTime)
                throw new EventConflictException("Registration cannot be cancelled after registration has closed.");

            registration.Status = StatusCancelled;
            registration.CancelledAtUtc = command.NowUtc.UtcDateTime;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(registration);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<PagedResult<AdminEventListItem>> ListAdminAsync(
        EventStatus? status,
        EventType? type,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var (safePage, safePageSize) = NormalizePaging(page, pageSize);
        var query = dbContext.Set<EventRecord>().AsNoTracking().AsQueryable();

        if (status.HasValue)
        {
            var statusValue = ToWire(status.Value);
            query = query.Where(e => e.Status == statusValue);
        }

        if (type.HasValue)
        {
            var typeValue = ToWire(type.Value);
            query = query.Where(e => e.EventType == typeValue);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var events = await ApplyEventSort(query, sort)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        var eventIds = events.Select(e => e.Id).ToList();
        var counts = await GetRegisteredCountsAsync(eventIds, cancellationToken);

        var items = events
            .Select(e =>
            {
                var registeredCount = counts.GetValueOrDefault(e.Id);
                return new AdminEventListItem(
                    ToModel(e),
                    registeredCount,
                    AvailableSeats(e.CapacityNullable, registeredCount));
            })
            .ToList();

        return new PagedResult<AdminEventListItem>(items, safePage, safePageSize, totalCount);
    }

    public async Task<EventDetails?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.Set<EventRecord>()
            .AsNoTracking()
            .Include(e => e.Sessions)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

        return entity is null ? null : ToDetails(entity);
    }

    public async Task<EventRecordModel> CreateEventAsync(
        EventCreateCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            ValidateEventInput(
                command.Slug,
                command.Title,
                command.StartsAtUtc,
                command.EndsAtUtc,
                command.Timezone,
                command.Location,
                command.MeetingUrl,
                command.ZoomMeetingId);

            var entity = new EventRecord
            {
                Id = Guid.NewGuid(),
                Slug = command.Slug.Trim(),
                Title = command.Title.Trim(),
                Description = command.Description,
                EventType = ToWire(command.EventType),
                Status = "draft",
                DeliveryMode = ToWire(command.DeliveryMode),
                StartsAtUtc = command.StartsAtUtc.UtcDateTime,
                EndsAtUtc = command.EndsAtUtc.UtcDateTime,
                Timezone = command.Timezone.Trim(),
                Location = command.Location,
                MeetingUrl = command.MeetingUrl,
                CapacityNullable = command.CapacityNullable,
                RecordingEnabled = command.RecordingEnabled,
                ZoomMeetingId = command.ZoomMeetingId,
                CreatedByUserId = command.CreatedByUserId,
                CreatedAtUtc = command.NowUtc.UtcDateTime,
                UpdatedAtUtc = command.NowUtc.UtcDateTime
            };

            dbContext.Set<EventRecord>().Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventRecordModel?> UpdateEventAsync(
        EventUpdateCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var entity = await LockEventAsync(command.Id, cancellationToken);
            if (entity is null)
                return null;

            ValidateEventInput(
                command.Slug,
                command.Title,
                command.StartsAtUtc,
                command.EndsAtUtc,
                command.Timezone,
                command.Location,
                command.MeetingUrl,
                command.ZoomMeetingId);

            var registeredCount = await CountActiveRegistrationsAsync(command.Id, cancellationToken);
            if (command.CapacityNullable.HasValue && registeredCount > command.CapacityNullable.Value)
                throw new EventConflictException("Capacity cannot be reduced below active registrations.");

            var startsAtUtc = command.StartsAtUtc.UtcDateTime;
            var endsAtUtc = command.EndsAtUtc.UtcDateTime;
            var existingSessions = await dbContext.Set<EventSessionRecord>()
                .AsNoTracking()
                .Where(s => s.EventId == command.Id)
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.StartsAtUtc)
                .ThenBy(s => s.Id)
                .ToListAsync(cancellationToken);

            var windowErrors = MyBackend.Modules.Events.Application.EventValidation.ValidateSessionsWithinEventWindow(
                startsAtUtc,
                endsAtUtc,
                existingSessions.Select(s => new MyBackend.Modules.Events.Application.EventValidation.EventSessionWindow(
                    s.Id,
                    s.Title,
                    s.StartsAtUtc,
                    s.EndsAtUtc)).ToList());

            if (windowErrors.Count > 0)
                throw new MyBackend.Modules.Events.Application.EventsValidationException(windowErrors);

            entity.Slug = command.Slug.Trim();
            entity.Title = command.Title.Trim();
            entity.Description = command.Description;
            entity.EventType = ToWire(command.EventType);
            entity.DeliveryMode = ToWire(command.DeliveryMode);
            entity.StartsAtUtc = startsAtUtc;
            entity.EndsAtUtc = endsAtUtc;
            entity.Timezone = command.Timezone.Trim();
            entity.Location = command.Location;
            entity.MeetingUrl = command.MeetingUrl;
            entity.CapacityNullable = command.CapacityNullable;
            entity.RecordingEnabled = command.RecordingEnabled;
            entity.ZoomMeetingId = command.ZoomMeetingId;
            entity.UpdatedAtUtc = command.NowUtc.UtcDateTime;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventRecordModel?> PublishEventAsync(
        Guid eventId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var entity = await LockEventAsync(eventId, cancellationToken);
            if (entity is null)
                return null;

            if (entity.Status != "draft")
                throw new EventConflictException("Only draft events can be published.");

            ValidateEventInput(
                entity.Slug,
                entity.Title,
                AsUtc(entity.StartsAtUtc),
                AsUtc(entity.EndsAtUtc),
                entity.Timezone,
                entity.Location,
                entity.MeetingUrl,
                entity.ZoomMeetingId);
            _ = ParseEventType(entity.EventType);
            var deliveryMode = ParseDeliveryMode(entity.DeliveryMode);

            if (string.IsNullOrWhiteSpace(entity.CreatedByUserId))
                throw new EventConflictException("Event creator is required.");

            var sessions = await dbContext.Set<EventSessionRecord>()
                .AsNoTracking()
                .Include(s => s.ZoomMeeting)
                .Where(s => s.EventId == eventId)
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.StartsAtUtc)
                .ThenBy(s => s.Id)
                .ToListAsync(cancellationToken);

            var publishErrors = MyBackend.Modules.Events.Application.EventValidation.ValidateSessionsWithinEventWindow(
                entity.StartsAtUtc,
                entity.EndsAtUtc,
                sessions.Select(s => new MyBackend.Modules.Events.Application.EventValidation.EventSessionWindow(
                    s.Id,
                    s.Title,
                    s.StartsAtUtc,
                    s.EndsAtUtc)).ToList());

            if (deliveryMode is EventDeliveryMode.Online or EventDeliveryMode.Hybrid)
            {
                var readinessErrors = MyBackend.Modules.Events.Application.EventValidation.ValidatePublishZoomReadiness(
                    deliveryMode,
                    sessions.Select(s => new MyBackend.Modules.Events.Application.EventValidation.EventSessionZoomReadiness(
                        s.Id,
                        s.Title,
                        s.JoinUrl,
                        s.ZoomMeeting?.ZoomMeetingId,
                        s.ZoomMeeting?.SyncStatus)).ToList());

                MyBackend.Modules.Events.Application.EventValidation.MergeErrors(publishErrors, readinessErrors);
            }

            if (publishErrors.Count > 0)
                throw new MyBackend.Modules.Events.Application.EventsValidationException(publishErrors);

            entity.Status = "published";
            entity.UpdatedAtUtc = nowUtc.UtcDateTime;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventRecordModel?> CancelEventAsync(
        EventCancelCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var entity = await LockEventAsync(command.EventId, cancellationToken);
            if (entity is null)
                return null;

            if (entity.Status != "published")
                throw new EventConflictException("Only published events can be cancelled.");

            var nowUtc = command.NowUtc.UtcDateTime;
            entity.Status = "cancelled";
            entity.UpdatedAtUtc = nowUtc;

            await dbContext.Database.ExecuteSqlAsync(
                $"UPDATE \"event_registrations\" SET \"status\" = 'cancelled', \"cancelled_at_utc\" = {nowUtc} WHERE \"event_id\" = {command.EventId} AND \"status\" = 'registered'",
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventRecordModel?> CompleteEventAsync(
        Guid eventId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var entity = await LockEventAsync(eventId, cancellationToken);
            if (entity is null)
                return null;

            if (entity.Status != "published")
                throw new EventConflictException("Only published events can be completed.");

            if (entity.EndsAtUtc > nowUtc.UtcDateTime)
                throw new EventConflictException("Event cannot be completed before it ends.");

            entity.Status = "completed";
            entity.UpdatedAtUtc = nowUtc.UtcDateTime;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventSession?> AddSessionAsync(
        EventSessionCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(command.EventId, cancellationToken);
            if (evt is null)
                return null;

            ValidateSessionCommand(command, evt);

            var entity = new EventSessionRecord
            {
                Id = Guid.NewGuid(),
                EventId = command.EventId,
                Title = command.Title.Trim(),
                StartsAtUtc = command.StartsAtUtc.UtcDateTime,
                EndsAtUtc = command.EndsAtUtc.UtcDateTime,
                HostName = command.HostName,
                JoinUrl = command.JoinUrl,
                SortOrder = command.SortOrder
            };

            dbContext.Set<EventSessionRecord>().Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<IReadOnlyList<EventSession>?> BulkAddSessionsAsync(
        Guid eventId,
        IReadOnlyList<EventSessionCommand> commands,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(eventId, cancellationToken);
            if (evt is null)
                return null;

            var hasExistingSessions = await dbContext.Set<EventSessionRecord>()
                .AsNoTracking()
                .AnyAsync(s => s.EventId == eventId, cancellationToken);

            if (hasExistingSessions)
                throw new EventConflictException("Cannot auto-generate sessions because this event already has sessions.");

            if (commands.Count is < 1 or > MyBackend.Modules.Events.Application.EventValidation.MaxBulkSessions)
                throw new EventConflictException($"Session count must be between 1 and {MyBackend.Modules.Events.Application.EventValidation.MaxBulkSessions}.");

            var totalMinutes = (long)Math.Floor((evt.EndsAtUtc - evt.StartsAtUtc).TotalMinutes);
            if (totalMinutes < commands.Count)
                throw new EventConflictException($"Event duration must be at least {commands.Count} minute(s) to create {commands.Count} session(s).");

            foreach (var command in commands)
            {
                ValidateSessionCommand(command, evt);
            }

            var overlapErrors = MyBackend.Modules.Events.Application.EventValidation.ValidateNoOverlaps(
                commands.Select(c => (c.StartsAtUtc.UtcDateTime, c.EndsAtUtc.UtcDateTime, c.Title.Trim())).ToList());
            if (overlapErrors.Count > 0)
                throw new MyBackend.Modules.Events.Application.EventsValidationException(overlapErrors);

            var entities = commands
                .Select(command => new EventSessionRecord
                {
                    Id = Guid.NewGuid(),
                    EventId = eventId,
                    Title = command.Title.Trim(),
                    StartsAtUtc = command.StartsAtUtc.UtcDateTime,
                    EndsAtUtc = command.EndsAtUtc.UtcDateTime,
                    HostName = command.HostName,
                    JoinUrl = command.JoinUrl,
                    SortOrder = command.SortOrder
                })
                .ToList();

            dbContext.Set<EventSessionRecord>().AddRange(entities);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return entities
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.StartsAtUtc)
                .ThenBy(s => s.Id)
                .Select(ToModel)
                .ToList();
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventSession?> UpdateSessionAsync(
        EventSessionCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(command.EventId, cancellationToken);
            if (evt is null || command.SessionId is null)
                return null;

            var entity = await dbContext.Set<EventSessionRecord>()
                .SingleOrDefaultAsync(
                    s => s.Id == command.SessionId.Value && s.EventId == command.EventId,
                    cancellationToken);

            if (entity is null)
                return null;

            ValidateSessionCommand(command, evt);

            entity.Title = command.Title.Trim();
            entity.StartsAtUtc = command.StartsAtUtc.UtcDateTime;
            entity.EndsAtUtc = command.EndsAtUtc.UtcDateTime;
            if (command.HostName is not null)
                entity.HostName = command.HostName;
            if (command.JoinUrl is not null)
                entity.JoinUrl = command.JoinUrl;
            entity.SortOrder = command.SortOrder;

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<bool> DeleteSessionAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(eventId, cancellationToken);
            if (evt is null)
                return false;

            var entity = await dbContext.Set<EventSessionRecord>()
                .SingleOrDefaultAsync(
                    s => s.Id == sessionId && s.EventId == eventId,
                    cancellationToken);

            if (entity is null)
                return false;

            var hasRegistrations = await dbContext.Set<EventRegistrationRecord>()
                .AsNoTracking()
                .AnyAsync(r => r.EventId == eventId && r.EventSessionId == sessionId, cancellationToken);

            if (hasRegistrations)
                throw new EventConflictException("Session has registrations and cannot be deleted.");

            dbContext.Set<EventSessionRecord>().Remove(entity);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    public async Task<EventZoomSessionContext?> GetZoomSessionContextAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var evt = await dbContext.Set<EventRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken);
        if (evt is null)
        {
            throw new EventNotFoundException($"Event {eventId} was not found.");
        }

        var session = await dbContext.Set<EventSessionRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.Id == sessionId && s.EventId == eventId,
                cancellationToken);
        if (session is null)
        {
            throw new EventNotFoundException($"Event {eventId} session {sessionId} was not found.");
        }

        var zoom = await dbContext.Set<EventSessionZoomMeetingRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(z => z.EventSessionId == sessionId, cancellationToken);
        var activeRegistrations = await dbContext.Set<EventRegistrationRecord>()
            .AsNoTracking()
            .CountAsync(
                r => r.EventId == eventId
                    && r.EventSessionId == sessionId
                    && r.Status == StatusRegistered,
                cancellationToken);

        return new EventZoomSessionContext(
            eventId,
            sessionId,
            evt.Title,
            evt.Description,
            evt.Status,
            evt.Timezone,
            evt.StartsAtUtc,
            evt.EndsAtUtc,
            session.Title,
            session.StartsAtUtc,
            session.EndsAtUtc,
            activeRegistrations,
            ToZoomStatus(eventId, sessionId, zoom));
    }

    public async Task<bool> TryClaimZoomMeetingAsync(
        Guid eventId,
        Guid sessionId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(eventId, cancellationToken);
            if (evt is null)
            {
                throw new EventNotFoundException($"Event {eventId} was not found.");
            }

            var session = await dbContext.Set<EventSessionRecord>()
                .SingleOrDefaultAsync(
                    s => s.Id == sessionId && s.EventId == eventId,
                    cancellationToken);
            if (session is null)
            {
                throw new EventNotFoundException($"Event {eventId} session {sessionId} was not found.");
            }

            var zoom = await dbContext.Set<EventSessionZoomMeetingRecord>()
                .SingleOrDefaultAsync(z => z.EventSessionId == sessionId, cancellationToken);

            if (zoom is not null)
            {
                if (!string.IsNullOrWhiteSpace(zoom.ZoomMeetingId)
                    || !string.IsNullOrWhiteSpace(zoom.ZoomMeetingUuid))
                {
                    throw new EventZoomConflictException("This session already has a Zoom meeting.");
                }

                if (zoom.SyncStatus == EventZoomSyncStatuses.Syncing)
                {
                    var uncertain = IsUncertainOutcome(zoom.LastSyncErrorCode);
                    var stale = zoom.UpdatedAtUtc <= nowUtc - TimeSpan.FromMinutes(2);
                    if (uncertain || !stale)
                    {
                        return false;
                    }
                    // Stale non-uncertain claim (process likely died before remote create call completed).
                    // Reclaim is allowed; caller must not use this for uncertain outcomes.
                }

                zoom.SyncStatus = EventZoomSyncStatuses.Syncing;
                zoom.LastSyncErrorCode = null;
                zoom.UpdatedAtUtc = nowUtc;
            }
            else
            {
                dbContext.Set<EventSessionZoomMeetingRecord>().Add(new EventSessionZoomMeetingRecord
                {
                    EventSessionId = sessionId,
                    SyncStatus = EventZoomSyncStatuses.Syncing,
                    CreatedAtUtc = nowUtc,
                    UpdatedAtUtc = nowUtc
                });
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
            {
                throw;
            }

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
            {
                throw;
            }

            throw conflict;
        }
    }

    public async Task SaveZoomMeetingAsync(
        Guid eventId,
        Guid sessionId,
        EventZoomMeetingSave save,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var evt = await LockEventAsync(eventId, cancellationToken);
            if (evt is null)
            {
                throw new EventNotFoundException($"Event {eventId} was not found.");
            }

            var session = await dbContext.Set<EventSessionRecord>()
                .SingleOrDefaultAsync(
                    s => s.Id == sessionId && s.EventId == eventId,
                    cancellationToken);
            if (session is null)
            {
                throw new EventNotFoundException($"Event {eventId} session {sessionId} was not found.");
            }

            var zoom = await dbContext.Set<EventSessionZoomMeetingRecord>()
                .SingleOrDefaultAsync(z => z.EventSessionId == sessionId, cancellationToken);
            if (zoom is null)
            {
                throw new EventNotFoundException($"Zoom meeting link for session {sessionId} was not found.");
            }

            zoom.ZoomMeetingId = NormalizeZoomValue(save.ZoomMeetingId, 120);
            zoom.ZoomMeetingUuid = NormalizeZoomValue(save.ZoomMeetingUuid, 191);
            zoom.SyncStatus = save.SyncStatus;
            zoom.LastSyncedAtUtc = save.LastSyncedAtUtc;
            zoom.LastSyncErrorCode = NormalizeZoomValue(save.LastSyncErrorCode, 64);
            zoom.UpdatedAtUtc = save.UpdatedAtUtc;

            if (save.UpdateJoinUrl)
            {
                session.JoinUrl = NormalizeZoomValue(save.JoinUrl, 1000);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
            {
                throw;
            }

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
            {
                throw;
            }

            throw conflict;
        }
    }

    public async Task<PagedResult<EventRegistrant>> ListRegistrationsAsync(
        Guid eventId,
        EventRegistrationStatus? status,
        EventAttendanceStatus? attendanceStatus,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var (safePage, safePageSize) = NormalizePaging(page, pageSize);
        var query = from registration in dbContext.Set<EventRegistrationRecord>().AsNoTracking()
                    join user in dbContext.Users.AsNoTracking()
                        on registration.UserId equals user.Id
                    where registration.EventId == eventId
                    select new { registration, user };

        if (status.HasValue)
        {
            var statusValue = ToWire(status.Value);
            query = query.Where(item => item.registration.Status == statusValue);
        }

        if (attendanceStatus.HasValue)
        {
            var attendanceValue = ToWire(attendanceStatus.Value);
            query = query.Where(item => item.registration.AttendanceStatus == attendanceValue);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.registration.RegisteredAtUtc)
            .ThenBy(item => item.registration.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(item => new EventRegistrant(
                ToModel(item.registration),
                item.user.FullName,
                item.user.Email))
            .ToList();

        return new PagedResult<EventRegistrant>(items, safePage, safePageSize, totalCount);
    }

    public async Task<EventRegistrationModel?> UpdateAttendanceAsync(
        Guid eventId,
        Guid registrationId,
        EventAttendanceStatus attendanceStatus,
        CancellationToken cancellationToken)
    {
        try
        {
            var entity = await dbContext.Set<EventRegistrationRecord>()
                .SingleOrDefaultAsync(
                    r => r.Id == registrationId && r.EventId == eventId,
                    cancellationToken);

            if (entity is null)
                return null;

            entity.AttendanceStatus = ToWire(attendanceStatus);
            await dbContext.SaveChangesAsync(cancellationToken);
            return ToModel(entity);
        }
        catch (DbUpdateException exception)
        {
            if (!TryTranslateWriteFailure(exception, out var conflict))
                throw;

            throw conflict;
        }
        catch (PostgresException exception)
        {
            if (!TryTranslateSqlState(exception.SqlState, out var conflict))
                throw;

            throw conflict;
        }
    }

    private Task<EventRecord?> LockEventAsync(
        Guid eventId,
        CancellationToken cancellationToken)
        => dbContext.Set<EventRecord>()
            .FromSql($"SELECT * FROM \"events\" WHERE \"id\" = {eventId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private static EventZoomMeetingStatus? ToZoomStatus(
        Guid eventId,
        Guid sessionId,
        EventSessionZoomMeetingRecord? zoom)
        => zoom is null
            ? null
            : new EventZoomMeetingStatus(
                eventId,
                sessionId,
                zoom.ZoomMeetingId,
                zoom.ZoomMeetingUuid,
                zoom.SyncStatus,
                zoom.LastSyncedAtUtc,
                zoom.LastSyncErrorCode,
                null,
                null,
                null,
                null,
                null);

    private static bool IsUncertainOutcome(string? errorCode)
        => string.Equals(errorCode, "remote_create_requested", StringComparison.Ordinal)
            || string.Equals(errorCode, "create_outcome_unknown", StringComparison.Ordinal)
            || string.Equals(errorCode, "persistence_failed_remote_created", StringComparison.Ordinal);

    private static string? NormalizeZoomValue(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength];
    }

    private Task<EventRegistrationRecord?> LockRegistrationAsync(
        Guid eventId,
        string userId,
        CancellationToken cancellationToken)
        => dbContext.Set<EventRegistrationRecord>()
            .FromSql(
                $"SELECT * FROM \"event_registrations\" WHERE \"event_id\" = {eventId} AND \"user_id\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<Guid, int>> GetRegisteredCountsAsync(
        IReadOnlyList<Guid> eventIds,
        CancellationToken cancellationToken)
    {
        if (eventIds.Count == 0)
            return [];

        return await dbContext.Set<EventRegistrationRecord>()
            .AsNoTracking()
            .Where(r => eventIds.Contains(r.EventId) && r.Status == StatusRegistered)
            .GroupBy(r => r.EventId)
            .Select(group => new { EventId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.EventId, item => item.Count, cancellationToken);
    }

    private async Task<Dictionary<Guid, EventRegistrationModel>> GetCurrentRegistrationsAsync(
        IReadOnlyList<Guid> eventIds,
        string? userId,
        CancellationToken cancellationToken)
    {
        if (eventIds.Count == 0 || string.IsNullOrWhiteSpace(userId))
            return [];

        var registrations = await dbContext.Set<EventRegistrationRecord>()
            .AsNoTracking()
            .Where(r => r.UserId == userId && eventIds.Contains(r.EventId))
            .ToListAsync(cancellationToken);

        return registrations.ToDictionary(r => r.EventId, ToModel);
    }

    private static IQueryable<EventRecord> ApplyEventSort(
        IQueryable<EventRecord> query,
        string sort)
    {
        if (string.Equals(sort, EventSorts.StartsAtDesc, StringComparison.OrdinalIgnoreCase))
            return query.OrderByDescending(e => e.StartsAtUtc).ThenBy(e => e.Id);

        return query.OrderBy(e => e.StartsAtUtc).ThenBy(e => e.Id);
    }

    private static (int Page, int PageSize) NormalizePaging(int page, int pageSize)
    {
        var normalizedPage = page < 1 ? DefaultPage : page;
        var normalizedPageSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        return (normalizedPage, normalizedPageSize);
    }

    private static int? AvailableSeats(int? capacity, int registeredCount)
        => capacity.HasValue ? Math.Max(0, capacity.Value - registeredCount) : null;

    private static string NormalizeSource(string? source)
    {
        var value = string.IsNullOrWhiteSpace(source) ? "web" : source.Trim();
        return value.Length > 32 ? value[..32] : value;
    }

    private static void ValidateEventInput(
        string slug,
        string title,
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc,
        string timezone,
        string? location,
        string? meetingUrl,
        string? zoomMeetingId)
    {
        if (!IsValidSlug(slug))
            throw new EventConflictException("slug must contain 3-200 chars: lowercase letters, numbers, hyphens.");

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 300)
            throw new EventConflictException("title is required and must be 300 characters or fewer.");

        if (startsAtUtc.Offset != TimeSpan.Zero || endsAtUtc.Offset != TimeSpan.Zero)
            throw new EventConflictException("Event timestamps must be UTC.");

        if (endsAtUtc <= startsAtUtc)
            throw new EventConflictException("endsAtUtc must be after startsAtUtc.");

        if (!IsValidTimeZone(timezone))
            throw new EventConflictException("timezone must be a valid IANA timezone identifier.");

        if (location?.Length > 500)
            throw new EventConflictException("location must be 500 characters or fewer.");

        if (meetingUrl?.Length > 1000)
            throw new EventConflictException("meetingUrl must be 1000 characters or fewer.");

        if (zoomMeetingId?.Length > 120)
            throw new EventConflictException("zoomMeetingId must be 120 characters or fewer.");
    }

    private static void ValidateSessionCommand(
        EventSessionCommand command,
        EventRecord evt)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Trim().Length > 300)
            throw new EventConflictException("Session title is required and must be 300 characters or fewer.");

        if (command.HostName?.Length > 200)
            throw new EventConflictException("hostName must be 200 characters or fewer.");

        if (command.JoinUrl?.Length > 1000)
            throw new EventConflictException("joinUrl must be 1000 characters or fewer.");

        if (command.SortOrder < 0)
            throw new EventConflictException("sortOrder must be zero or greater.");

        if (command.StartsAtUtc.Offset != TimeSpan.Zero || command.EndsAtUtc.Offset != TimeSpan.Zero)
            throw new EventConflictException("Session timestamps must be UTC.");

        if (command.EndsAtUtc <= command.StartsAtUtc)
            throw new EventConflictException("Session must end after it starts.");

        if (command.StartsAtUtc.UtcDateTime < evt.StartsAtUtc
            || command.StartsAtUtc.UtcDateTime > evt.EndsAtUtc
            || command.EndsAtUtc.UtcDateTime < evt.StartsAtUtc
            || command.EndsAtUtc.UtcDateTime > evt.EndsAtUtc)
            throw new EventConflictException("Session must be within the event time window.");
    }

    private static bool IsValidSlug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var slug = value.Trim();
        if (slug.Length is < 3 or > 200)
            return false;

        foreach (var character in slug)
        {
            if (!(char.IsLower(character) || char.IsDigit(character) || character == '-'))
                return false;
        }

        return slug[0] != '-' && slug[^1] != '-';
    }

    private static bool IsValidTimeZone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var timezone = value.Trim();
        if (timezone.Length is < 3 or > 64)
            return false;

        if (IanaFixedNames.Contains(timezone))
            return true;

        var hasIanaShape = timezone.StartsWith("Etc/", StringComparison.OrdinalIgnoreCase)
            || timezone.Contains('/');

        if (!hasIanaShape)
            return false;

        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(timezone, out var ianaId)
            && !string.Equals(timezone, ianaId, StringComparison.OrdinalIgnoreCase))
            return false;

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timezone, out _))
            return true;

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timezone);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    private static EventDetails ToDetails(EventRecord entity)
        => new(
            ToModel(entity),
            entity.Sessions
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.StartsAtUtc)
                .ThenBy(s => s.Id)
                .Select(ToModel)
                .ToList());

    private static EventRecordModel ToModel(EventRecord entity)
        => new(
            entity.Id,
            entity.Slug,
            entity.Title,
            entity.Description,
            ParseEventType(entity.EventType),
            ParseEventStatus(entity.Status),
            ParseDeliveryMode(entity.DeliveryMode),
            AsUtc(entity.StartsAtUtc),
            AsUtc(entity.EndsAtUtc),
            entity.Timezone,
            entity.Location,
            entity.MeetingUrl,
            entity.CapacityNullable,
            entity.RecordingEnabled,
            entity.ZoomMeetingId,
            entity.CreatedByUserId,
            AsUtc(entity.CreatedAtUtc),
            AsUtc(entity.UpdatedAtUtc));

    private static EventSession ToModel(EventSessionRecord entity)
        => new(
            entity.Id,
            entity.EventId,
            entity.Title,
            AsUtc(entity.StartsAtUtc),
            AsUtc(entity.EndsAtUtc),
            entity.HostName,
            entity.JoinUrl,
            entity.SortOrder);

    private static EventRegistrationModel ToModel(EventRegistrationRecord entity)
        => new(
            entity.Id,
            entity.EventId,
            entity.EventSessionId,
            entity.UserId,
            ParseRegistrationStatus(entity.Status),
            ParseAttendanceStatus(entity.AttendanceStatus),
            AsUtc(entity.RecordingConsentAtUtc),
            entity.Source,
            AsUtc(entity.RegisteredAtUtc),
            AsUtc(entity.CancelledAtUtc));

    private static DateTimeOffset AsUtc(DateTime value)
        => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? AsUtc(DateTime? value)
        => value is null ? null : AsUtc(value.Value);

    private static string ToWire(EventType value) => value switch
    {
        EventType.Webinar => "webinar",
        EventType.Live => "live",
        EventType.Meetup => "meetup",
        _ => throw new EventStoreException($"Unknown event type: {value}.")
    };

    private static string ToWire(EventStatus value) => value switch
    {
        EventStatus.Draft => "draft",
        EventStatus.Published => "published",
        EventStatus.Cancelled => "cancelled",
        EventStatus.Completed => "completed",
        _ => throw new EventStoreException($"Unknown event status: {value}.")
    };

    private static string ToWire(EventDeliveryMode value) => value switch
    {
        EventDeliveryMode.Online => "online",
        EventDeliveryMode.Offline => "offline",
        EventDeliveryMode.Hybrid => "hybrid",
        _ => throw new EventStoreException($"Unknown delivery mode: {value}.")
    };

    private static string ToWire(EventRegistrationStatus value) => value switch
    {
        EventRegistrationStatus.Registered => StatusRegistered,
        EventRegistrationStatus.Cancelled => StatusCancelled,
        _ => throw new EventStoreException($"Unknown registration status: {value}.")
    };

    private static string ToWire(EventAttendanceStatus value) => value switch
    {
        EventAttendanceStatus.Pending => "pending",
        EventAttendanceStatus.Attended => "attended",
        EventAttendanceStatus.NoShow => "no_show",
        _ => throw new EventStoreException($"Unknown attendance status: {value}.")
    };

    private static EventType ParseEventType(string value) => value switch
    {
        "webinar" => EventType.Webinar,
        "live" => EventType.Live,
        "meetup" => EventType.Meetup,
        _ => throw new EventStoreException($"Unknown stored event type: {value}.")
    };

    private static EventStatus ParseEventStatus(string value) => value switch
    {
        "draft" => EventStatus.Draft,
        "published" => EventStatus.Published,
        "cancelled" => EventStatus.Cancelled,
        "completed" => EventStatus.Completed,
        _ => throw new EventStoreException($"Unknown stored event status: {value}.")
    };

    private static EventDeliveryMode ParseDeliveryMode(string value) => value switch
    {
        "online" => EventDeliveryMode.Online,
        "offline" => EventDeliveryMode.Offline,
        "hybrid" => EventDeliveryMode.Hybrid,
        _ => throw new EventStoreException($"Unknown stored delivery mode: {value}.")
    };

    private static EventRegistrationStatus ParseRegistrationStatus(string value) => value switch
    {
        StatusRegistered => EventRegistrationStatus.Registered,
        StatusCancelled => EventRegistrationStatus.Cancelled,
        _ => throw new EventStoreException($"Unknown stored registration status: {value}.")
    };

    private static EventAttendanceStatus ParseAttendanceStatus(string value) => value switch
    {
        "pending" => EventAttendanceStatus.Pending,
        "attended" => EventAttendanceStatus.Attended,
        "no_show" => EventAttendanceStatus.NoShow,
        _ => throw new EventStoreException($"Unknown stored attendance status: {value}.")
    };

    private static bool TryTranslateWriteFailure(
        DbUpdateException exception,
        out EventConflictException conflict)
        => TryTranslateSqlState(FindPostgresSqlState(exception), out conflict);

    private static bool TryTranslateSqlState(
        string? sqlState,
        out EventConflictException conflict)
    {
        switch (sqlState)
        {
            case "23505":
                conflict = new EventConflictException("A unique constraint prevents this operation.");
                return true;
            case "23503":
                conflict = new EventConflictException("A related record prevents this operation.");
                return true;
            case "40001":
            case "40P01":
                conflict = new EventConflictException("The operation conflicted with another change.");
                return true;
            default:
                conflict = null!;
                return false;
        }
    }

    private static string? FindPostgresSqlState(Exception exception)
    {
        Exception? current = exception;
        while (current is not null)
        {
            if (current is PostgresException postgres)
                return postgres.SqlState;

            current = current.InnerException;
        }

        return null;
    }
}
