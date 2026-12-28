using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Domain;
using MyBackend.Modules.Events.Domain.Ports;

namespace MyBackend.Modules.Events.Application;

public sealed class EventsService(IEventStore store, TimeProvider clock) : IEventsService
{
    private const string SourceWeb = "web";

    public async Task<PagedResponseDto<EventListItemDto>> ListEventsAsync(
        EventListQuery query,
        string? currentUserId,
        CancellationToken cancellationToken)
    {
        var errors = EventValidation.ValidateEventListQuery(query);
        ValidateUtcFilter("from", query.From, errors);
        ValidateUtcFilter("to", query.To, errors);
        ThrowIfInvalid(errors);

        var (page, pageSize, sort) = EventValidation.NormalizePaging(
            query.Page,
            query.PageSize,
            query.Sort,
            EventSorts.StartsAtAsc);
        EventValidation.TryParseEventType(query.Type, out var type);

        var result = await store.ListPublishedAsync(
            clock.GetUtcNow(),
            query.From,
            query.To,
            type,
            query.Upcoming ?? false,
            sort,
            page,
            pageSize,
            NormalizeOptionalUserId(currentUserId),
            cancellationToken);

        return result.ToDto(item => item.ToDto());
    }

    public async Task<EventDetailDto> GetEventAsync(
        string slug,
        string? currentUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new EventsValidationException(new Dictionary<string, string[]>
            {
                ["slug"] = ["slug is required."]
            });
        }

        var details = await store.GetPublishedBySlugAsync(slug.Trim(), cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        var userId = NormalizeOptionalUserId(currentUserId);
        var registration = userId is null
            ? null
            : await store.GetRegistrationAsync(details.Event.Id, userId, cancellationToken);
        var registeredCount = await store.CountActiveRegistrationsAsync(details.Event.Id, cancellationToken);

        return details.ToDto(registration, registeredCount);
    }

    public async Task<EventRegistrationResponseDto> RegisterAsync(
        Guid eventId,
        RegisterForEventRequest request,
        string currentUserId,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId(currentUserId, "currentUserId");
        var details = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        var errors = EventValidation.ValidateRegistration(request, details.Event.RecordingEnabled);
        if (request.EventSessionId.HasValue
            && !details.Sessions.Any(session => session.Id == request.EventSessionId.Value))
        {
            errors["eventSessionId"] = ["eventSessionId must belong to this event."];
        }

        ThrowIfInvalid(errors);

        var nowUtc = clock.GetUtcNow();
        if (details.Event.Status != EventStatus.Published)
            throw new EventConflictException("Event is not open for registration.");

        if (details.Event.StartsAtUtc <= nowUtc)
            throw new EventConflictException("Event has already started.");

        var registration = await store.RegisterAsync(
            new RegistrationCreateCommand(
                eventId,
                request.EventSessionId,
                userId,
                request.RecordingConsent,
                nowUtc,
                SourceWeb),
            cancellationToken);

        return registration.ToResponseDto();
    }

    public async Task<EventRegistrationResponseDto> CancelRegistrationAsync(
        Guid eventId,
        string currentUserId,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId(currentUserId, "currentUserId");
        var registration = await store.CancelRegistrationAsync(
            new RegistrationCancelCommand(eventId, userId, clock.GetUtcNow()),
            cancellationToken)
            ?? throw new EventsNotFoundException("Registration was not found.");

        return registration.ToResponseDto();
    }

    public async Task<AdminPagedResponseDto<AdminEventListItemDto>> ListAdminEventsAsync(
        AdminEventListQuery query,
        CancellationToken cancellationToken)
    {
        ThrowIfInvalid(EventValidation.ValidateAdminEventListQuery(query));

        var (page, pageSize, sort) = EventValidation.NormalizePaging(
            query.Page,
            query.PageSize,
            query.Sort,
            EventSorts.StartsAtAsc);
        EventValidation.TryParseEventStatus(query.Status, out var status);
        EventValidation.TryParseEventType(query.Type, out var type);

        var result = await store.ListAdminAsync(status, type, sort, page, pageSize, cancellationToken);
        return new AdminPagedResponseDto<AdminEventListItemDto>(
            result.Items.Select(item => item.ToAdminDto()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    public async Task<AdminEventDetailDto> CreateEventAsync(
        CreateEventRequest request,
        string adminUserId,
        CancellationToken cancellationToken)
    {
        var creatorUserId = RequireUserId(adminUserId, "adminUserId");
        ThrowIfInvalid(EventValidation.ValidateCreate(request));

        var created = await store.CreateEventAsync(
            new EventCreateCommand(
                request.Slug!.Trim(),
                request.Title!.Trim(),
                request.Description,
                RequiredEventType(request.EventType),
                EventStatus.Draft,
                RequiredDeliveryMode(request.DeliveryMode),
                request.StartsAtUtc!.Value,
                request.EndsAtUtc!.Value,
                request.Timezone!.Trim(),
                request.Location,
                request.MeetingUrl,
                request.Capacity,
                request.RecordingEnabled,
                request.ZoomMeetingId,
                creatorUserId,
                clock.GetUtcNow()),
            cancellationToken);

        return await BuildAdminDetailAsync(created.Id, cancellationToken);
    }

    public Task<AdminEventDetailDto> GetAdminEventAsync(
        Guid eventId,
        CancellationToken cancellationToken)
        => BuildAdminDetailAsync(eventId, cancellationToken);

    public async Task<AdminEventDetailDto> UpdateEventAsync(
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfInvalid(EventValidation.ValidateUpdate(request));

        var updated = await store.UpdateEventAsync(
            new EventUpdateCommand(
                eventId,
                request.Slug!.Trim(),
                request.Title!.Trim(),
                request.Description,
                RequiredEventType(request.EventType),
                RequiredDeliveryMode(request.DeliveryMode),
                request.StartsAtUtc!.Value,
                request.EndsAtUtc!.Value,
                request.Timezone!.Trim(),
                request.Location,
                request.MeetingUrl,
                request.Capacity,
                request.RecordingEnabled,
                request.ZoomMeetingId,
                clock.GetUtcNow()),
            cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return await BuildAdminDetailAsync(updated.Id, cancellationToken);
    }

    public async Task<AdminEventDetailDto> PublishEventAsync(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var updated = await store.PublishEventAsync(eventId, clock.GetUtcNow(), cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return await BuildAdminDetailAsync(updated.Id, cancellationToken);
    }

    public async Task<AdminEventDetailDto> CancelEventAsync(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var updated = await store.CancelEventAsync(
            new EventCancelCommand(eventId, clock.GetUtcNow()),
            cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return await BuildAdminDetailAsync(updated.Id, cancellationToken);
    }

    public async Task<AdminEventDetailDto> CompleteEventAsync(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var updated = await store.CompleteEventAsync(eventId, clock.GetUtcNow(), cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return await BuildAdminDetailAsync(updated.Id, cancellationToken);
    }

    public async Task<AdminEventSessionDto> AddSessionAsync(
        Guid eventId,
        UpsertEventSessionRequest request,
        CancellationToken cancellationToken)
    {
        var details = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        ThrowIfInvalid(EventValidation.ValidateSession(
            request,
            details.Event.StartsAtUtc,
            details.Event.EndsAtUtc));

        var session = await store.AddSessionAsync(
            new EventSessionCommand(
                eventId,
                null,
                request.Title!.Trim(),
                request.StartsAtUtc!.Value,
                request.EndsAtUtc!.Value,
                request.HostName,
                request.JoinUrl,
                request.SortOrder ?? 0),
            cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return session.ToAdminDto();
    }

    public async Task<IReadOnlyList<AdminEventSessionDto>> BulkAddSessionsAsync(
        Guid eventId,
        BulkCreateEventSessionsRequest request,
        CancellationToken cancellationToken)
    {
        var details = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        if (details.Sessions.Count > 0)
            throw new EventConflictException("Cannot auto-generate sessions because this event already has sessions.");

        ThrowIfInvalid(EventValidation.ValidateBulkSessions(
            request.Sessions,
            details.Event.StartsAtUtc,
            details.Event.EndsAtUtc));

        var commands = request.Sessions!
            .Select((item, index) => new EventSessionCommand(
                eventId,
                null,
                item.Title!.Trim(),
                item.StartsAtUtc!.Value,
                item.EndsAtUtc!.Value,
                item.HostName,
                item.JoinUrl,
                item.SortOrder ?? (index + 1)))
            .ToList();

        var created = await store.BulkAddSessionsAsync(eventId, commands, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        return created.Select(s => s.ToAdminDto()).ToList();
    }

    public async Task<AdminEventSessionDto> UpdateSessionAsync(
        Guid eventId,
        Guid sessionId,
        UpsertEventSessionRequest request,
        CancellationToken cancellationToken)
    {
        var details = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        var existing = details.Sessions.FirstOrDefault(session => session.Id == sessionId)
            ?? throw new EventsNotFoundException("Session was not found.");

        ThrowIfInvalid(EventValidation.ValidateSession(
            request,
            details.Event.StartsAtUtc,
            details.Event.EndsAtUtc));

        var session = await store.UpdateSessionAsync(
            new EventSessionCommand(
                eventId,
                sessionId,
                request.Title!.Trim(),
                request.StartsAtUtc!.Value,
                request.EndsAtUtc!.Value,
                request.HostName,
                request.JoinUrl,
                request.SortOrder ?? existing.SortOrder),
            cancellationToken)
            ?? throw new EventsNotFoundException("Session was not found.");

        return session.ToAdminDto();
    }

    public async Task DeleteSessionAsync(
        Guid eventId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var deleted = await store.DeleteSessionAsync(eventId, sessionId, cancellationToken);
        if (!deleted)
            throw new EventsNotFoundException("Session was not found.");
    }

    public async Task<AdminPagedResponseDto<AdminRegistrantDto>> ListRegistrationsAsync(
        Guid eventId,
        AdminRegistrationsQuery query,
        CancellationToken cancellationToken)
    {
        ThrowIfInvalid(EventValidation.ValidateAdminRegistrationsQuery(query));
        _ = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");

        var (page, pageSize, _) = EventValidation.NormalizePaging(
            query.Page,
            query.PageSize,
            null,
            EventSorts.StartsAtAsc);
        EventValidation.TryParseRegistrationStatus(query.Status, out var status);
        EventValidation.TryParseAttendanceStatus(query.AttendanceStatus, out var attendanceStatus);

        var result = await store.ListRegistrationsAsync(
            eventId,
            status,
            attendanceStatus,
            page,
            pageSize,
            cancellationToken);

        return new AdminPagedResponseDto<AdminRegistrantDto>(
            result.Items.Select(item => item.ToDto()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    public async Task<AdminRegistrantDto> UpdateAttendanceAsync(
        Guid eventId,
        Guid registrationId,
        UpdateAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfInvalid(EventValidation.ValidateAttendance(request));
        EventValidation.TryParseAttendanceStatus(request.AttendanceStatus, out var attendanceStatus);

        var updated = await store.UpdateAttendanceAsync(
            eventId,
            registrationId,
            attendanceStatus ?? throw new EventsValidationException(new Dictionary<string, string[]>
            {
                ["attendanceStatus"] = ["attendanceStatus must be one of: pending, attended, no_show."]
            }),
            cancellationToken)
            ?? throw new EventsNotFoundException("Registration was not found.");

        return await FindAdminRegistrantAsync(eventId, updated.Id, cancellationToken);
    }

    private async Task<AdminEventDetailDto> BuildAdminDetailAsync(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var details = await store.GetByIdAsync(eventId, cancellationToken)
            ?? throw new EventsNotFoundException("Event was not found.");
        var registeredCount = await store.CountActiveRegistrationsAsync(eventId, cancellationToken);

        return details.ToAdminDto(registeredCount);
    }

    private async Task<AdminRegistrantDto> FindAdminRegistrantAsync(
        Guid eventId,
        Guid registrationId,
        CancellationToken cancellationToken)
    {
        var page = 1;
        while (true)
        {
            var result = await store.ListRegistrationsAsync(
                eventId,
                null,
                null,
                page,
                EventValidation.MaxPageSize,
                cancellationToken);

            var match = result.Items.FirstOrDefault(item => item.Registration.Id == registrationId);
            if (match is not null)
                return match.ToDto();

            if (result.Items.Count == 0 || page * result.PageSize >= result.TotalCount)
                break;

            page++;
        }

        throw new EventsNotFoundException("Registration was not found.");
    }

    private static void ThrowIfInvalid(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
            throw new EventsValidationException(errors);
    }

    private static void ValidateUtcFilter(
        string field,
        DateTimeOffset? value,
        Dictionary<string, string[]> errors)
    {
        if (value.HasValue && value.Value.Offset != TimeSpan.Zero)
            errors[field] = [$"{field} must be in UTC (offset 00:00)."];
    }

    private static string? NormalizeOptionalUserId(string? userId)
        => string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();

    private static string RequireUserId(string? userId, string field)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new EventsValidationException(new Dictionary<string, string[]>
            {
                [field] = [$"{field} is required."]
            });
        }

        return userId.Trim();
    }

    private static EventType RequiredEventType(string? value)
    {
        if (!EventValidation.TryParseEventType(value, out var result) || result is null)
        {
            throw new EventsValidationException(new Dictionary<string, string[]>
            {
                ["eventType"] = ["eventType must be one of: webinar, live, meetup."]
            });
        }

        return result.Value;
    }

    private static EventDeliveryMode RequiredDeliveryMode(string? value)
    {
        if (!EventValidation.TryParseDeliveryMode(value, out var result) || result is null)
        {
            throw new EventsValidationException(new Dictionary<string, string[]>
            {
                ["deliveryMode"] = ["deliveryMode must be one of: online, offline, hybrid."]
            });
        }

        return result.Value;
    }
}
