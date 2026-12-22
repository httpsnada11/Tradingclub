using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Domain;

namespace MyBackend.Modules.Events.Application;

public static class EventMapping
{
    public static EventListItemDto ToDto(this EventListItem item)
    {
        var e = item.Event;
        var reg = item.CurrentUserRegistration;
        var isJoinEligible = IsJoinEligible(e.Status, reg);
        return new EventListItemDto(
            e.Id,
            e.Slug,
            e.Title,
            e.Description,
            ToWire(e.EventType),
            ToWire(e.DeliveryMode),
            e.StartsAtUtc.UtcDateTime,
            e.EndsAtUtc.UtcDateTime,
            e.Timezone,
            e.Location,
            isJoinEligible ? EventJoinUrlValidator.NormalizeSafeJoinUrl(e.MeetingUrl) : null,
            e.CapacityNullable,
            item.AvailableSeats,
            e.RecordingEnabled,
            reg is { Status: EventRegistrationStatus.Registered },
            reg is null ? null : ToWire(reg.Status));
    }

    public static EventDetailDto ToDto(this EventDetails details, EventRegistrationModel? myRegistration, int registeredCount)
    {
        var e = details.Event;
        var isJoinEligible = IsJoinEligible(e.Status, myRegistration);
        var availableSeats = e.CapacityNullable.HasValue
            ? Math.Max(0, e.CapacityNullable.Value - registeredCount)
            : (int?)null;

        return new EventDetailDto(
            e.Id,
            e.Slug,
            e.Title,
            e.Description,
            ToWire(e.EventType),
            ToWire(e.Status),
            ToWire(e.DeliveryMode),
            e.StartsAtUtc.UtcDateTime,
            e.EndsAtUtc.UtcDateTime,
            e.Timezone,
            e.Location,
            isJoinEligible ? EventJoinUrlValidator.NormalizeSafeJoinUrl(e.MeetingUrl) : null,
            e.CapacityNullable,
            availableSeats,
            e.RecordingEnabled,
            null,
            details.Sessions.Select(session =>
            {
                var includeJoinUrl = isJoinEligible
                    && (myRegistration!.EventSessionId is null || myRegistration.EventSessionId == session.Id);
                return session.ToDto(includeJoinUrl);
            }).ToList(),
            myRegistration?.ToMyDto());
    }

    public static EventSessionDto ToDto(this EventSession session, bool includeJoinUrl = false) =>
        new(
            session.Id,
            session.EventId,
            session.Title,
            session.StartsAtUtc.UtcDateTime,
            session.EndsAtUtc.UtcDateTime,
            session.HostName,
            includeJoinUrl ? EventJoinUrlValidator.NormalizeSafeJoinUrl(session.JoinUrl) : null,
            session.SortOrder);

    private static bool IsJoinEligible(EventStatus status, EventRegistrationModel? registration)
        => status == EventStatus.Published
            && registration is { Status: EventRegistrationStatus.Registered };

    public static AdminEventSessionDto ToAdminDto(this EventSession session) =>
        new(session.Id, session.EventId, session.Title, session.StartsAtUtc.UtcDateTime, session.EndsAtUtc.UtcDateTime, session.HostName, session.JoinUrl, session.SortOrder);

    public static MyEventRegistrationDto ToMyDto(this EventRegistrationModel reg) =>
        new(reg.Id, reg.EventId, reg.EventSessionId, ToWire(reg.Status), ToWire(reg.AttendanceStatus), reg.RecordingConsentAtUtc?.UtcDateTime, reg.RegisteredAtUtc.UtcDateTime, reg.CancelledAtUtc?.UtcDateTime);

    public static EventRegistrationResponseDto ToResponseDto(this EventRegistrationModel reg) =>
        new(reg.Id, reg.EventId, reg.EventSessionId, ToWire(reg.Status), ToWire(reg.AttendanceStatus), reg.RecordingConsentAtUtc?.UtcDateTime, reg.RegisteredAtUtc.UtcDateTime);

    public static AdminEventListItemDto ToAdminDto(this AdminEventListItem item)
    {
        var e = item.Event;
        return new AdminEventListItemDto(e.Id, e.Slug, e.Title, ToWire(e.EventType), ToWire(e.Status), ToWire(e.DeliveryMode), e.StartsAtUtc.UtcDateTime, e.EndsAtUtc.UtcDateTime, e.Timezone, e.CapacityNullable, item.RegisteredCount, item.AvailableSeats, e.RecordingEnabled);
    }

    public static AdminEventDetailDto ToAdminDto(this EventDetails details, int registeredCount)
    {
        var e = details.Event;
        var availableSeats = e.CapacityNullable.HasValue
            ? Math.Max(0, e.CapacityNullable.Value - registeredCount)
            : (int?)null;
        return new AdminEventDetailDto(
            e.Id, e.Slug, e.Title, e.Description, ToWire(e.EventType), ToWire(e.Status), ToWire(e.DeliveryMode),
            e.StartsAtUtc.UtcDateTime, e.EndsAtUtc.UtcDateTime, e.Timezone, e.Location, e.MeetingUrl, e.CapacityNullable,
            registeredCount, availableSeats, e.RecordingEnabled, e.ZoomMeetingId, e.CreatedByUserId, e.CreatedAtUtc.UtcDateTime, e.UpdatedAtUtc.UtcDateTime,
            details.Sessions.Select(ToAdminDto).ToList());
    }

    public static AdminRegistrantDto ToDto(this EventRegistrant item)
    {
        var r = item.Registration;
        return new AdminRegistrantDto(r.Id, r.EventId, r.EventSessionId, r.UserId, item.UserFullName, item.UserEmail, ToWire(r.Status), ToWire(r.AttendanceStatus), r.RecordingConsentAtUtc?.UtcDateTime, r.RegisteredAtUtc.UtcDateTime, r.CancelledAtUtc?.UtcDateTime);
    }

    public static PagedResponseDto<TDto> ToDto<T, TDto>(this PagedResult<T> result, Func<T, TDto> map) =>
        new(result.Items.Select(map).ToList(), result.Page, result.PageSize, result.TotalCount);

    public static string ToWire(EventType value) => value switch
    {
        EventType.Webinar => "webinar",
        EventType.Live => "live",
        EventType.Meetup => "meetup",
        _ => "webinar"
    };

    public static string ToWire(EventStatus value) => value switch
    {
        EventStatus.Draft => "draft",
        EventStatus.Published => "published",
        EventStatus.Cancelled => "cancelled",
        EventStatus.Completed => "completed",
        _ => "draft"
    };

    public static string ToWire(EventDeliveryMode value) => value switch
    {
        EventDeliveryMode.Online => "online",
        EventDeliveryMode.Offline => "offline",
        EventDeliveryMode.Hybrid => "hybrid",
        _ => "online"
    };

    public static string ToWire(EventRegistrationStatus value) => value switch
    {
        EventRegistrationStatus.Registered => "registered",
        EventRegistrationStatus.Cancelled => "cancelled",
        _ => "registered"
    };

    public static string ToWire(EventAttendanceStatus value) => value switch
    {
        EventAttendanceStatus.Pending => "pending",
        EventAttendanceStatus.Attended => "attended",
        EventAttendanceStatus.NoShow => "no_show",
        _ => "pending"
    };
}
