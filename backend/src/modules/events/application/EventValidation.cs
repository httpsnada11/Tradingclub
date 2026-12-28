using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Domain;

namespace MyBackend.Modules.Events.Application;

public static class EventValidation
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxBulkSessions = 20;
    private const int MaxTimeZoneIdLength = 64;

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

    public static Dictionary<string, string[]> ValidateEventListQuery(EventListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePaging(query.Page, query.PageSize, errors);
        ValidateSort(query.Sort, errors);

        if (!TryParseEventType(query.Type, out _))
            errors["type"] = ["type must be one of: webinar, live, meetup."];

        if (query.From.HasValue && query.To.HasValue && query.From > query.To)
            errors["range"] = ["from must be earlier than or equal to to."];

        return errors;
    }

    public static Dictionary<string, string[]> ValidateAdminEventListQuery(AdminEventListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePaging(query.Page, query.PageSize, errors);
        ValidateSort(query.Sort, errors);

        if (!TryParseEventStatus(query.Status, out _))
            errors["status"] = ["status must be one of: draft, published, cancelled, completed."];

        if (!TryParseEventType(query.Type, out _))
            errors["type"] = ["type must be one of: webinar, live, meetup."];

        return errors;
    }

    public static Dictionary<string, string[]> ValidateAdminRegistrationsQuery(AdminRegistrationsQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePaging(query.Page, query.PageSize, errors);

        if (!TryParseRegistrationStatus(query.Status, out _))
            errors["status"] = ["status must be one of: registered, cancelled."];

        if (!TryParseAttendanceStatus(query.AttendanceStatus, out _))
            errors["attendanceStatus"] = ["attendanceStatus must be one of: pending, attended, no_show."];

        return errors;
    }

    public static Dictionary<string, string[]> ValidateCreate(CreateEventRequest request)
        => ValidateEventFields(request.Slug, request.Title, request.EventType, request.DeliveryMode, request.StartsAtUtc, request.EndsAtUtc, request.Timezone, request.Capacity, request.Location, request.MeetingUrl);

    public static Dictionary<string, string[]> ValidateUpdate(UpdateEventRequest request)
        => ValidateEventFields(request.Slug, request.Title, request.EventType, request.DeliveryMode, request.StartsAtUtc, request.EndsAtUtc, request.Timezone, request.Capacity, request.Location, request.MeetingUrl);

    public static Dictionary<string, string[]> ValidateSession(UpsertEventSessionRequest request, DateTimeOffset eventStartsAtUtc, DateTimeOffset eventEndsAtUtc)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Title))
            errors["title"] = ["title is required."];

        if (request.StartsAtUtc is null)
            errors["startsAtUtc"] = ["startsAtUtc is required."];
        else if (request.StartsAtUtc.Value.Offset != TimeSpan.Zero)
            errors["startsAtUtc"] = ["startsAtUtc must be in UTC (offset 00:00)."];

        if (request.EndsAtUtc is null)
            errors["endsAtUtc"] = ["endsAtUtc is required."];
        else if (request.EndsAtUtc.Value.Offset != TimeSpan.Zero)
            errors["endsAtUtc"] = ["endsAtUtc must be in UTC (offset 00:00)."];

        if (request.StartsAtUtc.HasValue && request.EndsAtUtc.HasValue)
        {
            var rangeErrors = new List<string>();
            if (request.EndsAtUtc <= request.StartsAtUtc)
                rangeErrors.Add("endsAtUtc must be after startsAtUtc.");
            if (request.StartsAtUtc < eventStartsAtUtc
                || request.StartsAtUtc > eventEndsAtUtc
                || request.EndsAtUtc < eventStartsAtUtc
                || request.EndsAtUtc > eventEndsAtUtc)
                rangeErrors.Add("session must be within the event time window.");
            if (rangeErrors.Count > 0)
                errors["range"] = rangeErrors.ToArray();
        }

        if (request.SortOrder is < 0)
            errors["sortOrder"] = ["sortOrder must be zero or greater."];

        return errors;
    }

    public static Dictionary<string, string[]> ValidateBulkSessions(
        IReadOnlyList<UpsertEventSessionRequest>? sessions,
        DateTimeOffset eventStartsAtUtc,
        DateTimeOffset eventEndsAtUtc)
    {
        var errors = new Dictionary<string, string[]>();
        if (sessions is null || sessions.Count == 0)
        {
            errors["sessions"] = ["At least one session is required."];
            return errors;
        }

        if (sessions.Count > MaxBulkSessions)
        {
            errors["sessions"] = [$"Cannot generate more than {MaxBulkSessions} sessions at once."];
            return errors;
        }

        var totalMinutes = (long)Math.Floor((eventEndsAtUtc - eventStartsAtUtc).TotalMinutes);
        if (totalMinutes < sessions.Count)
        {
            errors["sessions"] = [$"Event duration must be at least {sessions.Count} minute(s) to create {sessions.Count} session(s)."];
            return errors;
        }

        var validRanges = new List<(int Index, DateTimeOffset Start, DateTimeOffset End, string Title)>();
        for (var i = 0; i < sessions.Count; i++)
        {
            var item = sessions[i];
            if (item is null)
            {
                errors[$"sessions[{i}]"] = ["Session entry is required."];
                continue;
            }

            var itemErrors = ValidateSession(item, eventStartsAtUtc, eventEndsAtUtc);
            foreach (var (key, messages) in itemErrors)
            {
                errors[$"sessions[{i}].{key}"] = messages;
            }

            if (itemErrors.Count == 0 && item.StartsAtUtc.HasValue && item.EndsAtUtc.HasValue)
            {
                validRanges.Add((i, item.StartsAtUtc.Value, item.EndsAtUtc.Value, item.Title?.Trim() ?? $"Session {i + 1}"));
            }
        }

        var overlapErrors = ValidateNoOverlaps(validRanges.Select(r => (r.Start.UtcDateTime, r.End.UtcDateTime, r.Title)).ToList());
        if (overlapErrors.Count > 0)
        {
            MergeErrors(errors, overlapErrors);
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateNoOverlaps(
        IReadOnlyList<(DateTime StartsAtUtc, DateTime EndsAtUtc, string Title)> sessions)
    {
        var errors = new Dictionary<string, string[]>();
        if (sessions.Count < 2)
            return errors;

        var ordered = sessions
            .OrderBy(s => s.StartsAtUtc)
            .ThenBy(s => s.EndsAtUtc)
            .ToList();

        var issues = new List<string>();
        for (var i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            if (prev.EndsAtUtc > curr.StartsAtUtc)
            {
                issues.Add($"Sessions '{prev.Title}' and '{curr.Title}' overlap.");
            }
        }

        if (issues.Count > 0)
            errors["overlap"] = issues.ToArray();

        return errors;
    }

    public static Dictionary<string, string[]> ValidateRegistration(RegisterForEventRequest request, bool recordingEnabled)
    {
        var errors = new Dictionary<string, string[]>();
        if (recordingEnabled && !request.RecordingConsent)
            errors["recordingConsent"] = ["recordingConsent is required when recording is enabled for this event."];
        return errors;
    }

    public static Dictionary<string, string[]> ValidateAttendance(UpdateAttendanceRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (!TryParseAttendanceStatus(request.AttendanceStatus, out var status) || status is null)
            errors["attendanceStatus"] = ["attendanceStatus must be one of: pending, attended, no_show."];
        return errors;
    }

    public sealed record EventSessionWindow(
        Guid SessionId,
        string Title,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc);

    public static Dictionary<string, string[]> ValidateSessionsWithinEventWindow(
        DateTime eventStartsAtUtc,
        DateTime eventEndsAtUtc,
        IReadOnlyList<EventSessionWindow> sessions)
    {
        var errors = new Dictionary<string, string[]>();
        var issues = new List<string>();

        foreach (var session in sessions)
        {
            var label = string.IsNullOrWhiteSpace(session.Title)
                ? session.SessionId.ToString()
                : $"{session.Title.Trim()} ({session.SessionId})";

            if (session.EndsAtUtc <= session.StartsAtUtc)
                issues.Add($"Session '{label}' must end after it starts.");

            if (session.StartsAtUtc < eventStartsAtUtc
                || session.StartsAtUtc > eventEndsAtUtc
                || session.EndsAtUtc < eventStartsAtUtc
                || session.EndsAtUtc > eventEndsAtUtc)
                issues.Add($"Session '{label}' falls outside the event time window.");
        }

        if (issues.Count > 0)
            errors["sessions"] = issues.ToArray();

        return errors;
    }

    public static void MergeErrors(
        Dictionary<string, string[]> target,
        IReadOnlyDictionary<string, string[]> source)
    {
        foreach (var (key, messages) in source)
        {
            if (target.TryGetValue(key, out var existing))
            {
                target[key] = existing.Concat(messages).Distinct().ToArray();
            }
            else
            {
                target[key] = messages.ToArray();
            }
        }
    }

    public sealed record EventSessionZoomReadiness(
        Guid SessionId,
        string Title,
        string? JoinUrl,
        string? ZoomMeetingId,
        string? SyncStatus);

    public static Dictionary<string, string[]> ValidatePublishZoomReadiness(
        EventDeliveryMode deliveryMode,
        IReadOnlyList<EventSessionZoomReadiness> sessions)
    {
        var errors = new Dictionary<string, string[]>();
        if (deliveryMode == EventDeliveryMode.Offline)
            return errors;

        if (sessions.Count == 0)
        {
            errors["sessions"] = ["Online and hybrid events require at least one session with a synced Zoom meeting before publishing."];
            return errors;
        }

        var sessionIssues = new List<string>();
        foreach (var session in sessions)
        {
            var label = string.IsNullOrWhiteSpace(session.Title)
                ? session.SessionId.ToString()
                : $"{session.Title.Trim()} ({session.SessionId})";

            if (string.IsNullOrWhiteSpace(session.ZoomMeetingId) && string.IsNullOrWhiteSpace(session.SyncStatus))
            {
                sessionIssues.Add($"Session '{label}' is missing a linked Zoom meeting.");
                continue;
            }

            if (!string.Equals(session.SyncStatus, EventZoomSyncStatuses.Synced, StringComparison.Ordinal))
            {
                var statusText = string.IsNullOrWhiteSpace(session.SyncStatus) ? "unknown" : session.SyncStatus;
                sessionIssues.Add($"Session '{label}' Zoom meeting is not synced (status: {statusText}).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(session.ZoomMeetingId))
            {
                sessionIssues.Add($"Session '{label}' is missing a Zoom meeting ID.");
                continue;
            }

            if (EventJoinUrlValidator.NormalizeSafeJoinUrl(session.JoinUrl) is null)
            {
                sessionIssues.Add($"Session '{label}' is missing a valid HTTPS Zoom join URL.");
            }
        }

        if (sessionIssues.Count > 0)
        {
            errors["zoom"] = sessionIssues.ToArray();
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateEventFields(
        string? slug,
        string? title,
        string? eventType,
        string? deliveryMode,
        DateTimeOffset? startsAtUtc,
        DateTimeOffset? endsAtUtc,
        string? timezone,
        int? capacity,
        string? location,
        string? meetingUrl)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(slug))
            errors["slug"] = ["slug is required."];
        else if (!IsValidSlug(slug))
            errors["slug"] = ["slug must contain 3-200 chars: lowercase letters, numbers, hyphens."];

        if (string.IsNullOrWhiteSpace(title))
            errors["title"] = ["title is required."];
        else if (title.Trim().Length > 300)
            errors["title"] = ["title must be 300 characters or fewer."];

        if (!TryParseEventType(eventType, out var parsedType) || parsedType is null)
            errors["eventType"] = ["eventType must be one of: webinar, live, meetup."];

        if (!TryParseDeliveryMode(deliveryMode, out _))
            errors["deliveryMode"] = ["deliveryMode must be one of: online, offline, hybrid."];

        if (startsAtUtc is null)
            errors["startsAtUtc"] = ["startsAtUtc is required."];
        else if (startsAtUtc.Value.Offset != TimeSpan.Zero)
            errors["startsAtUtc"] = ["startsAtUtc must be in UTC (offset 00:00)."];

        if (endsAtUtc is null)
            errors["endsAtUtc"] = ["endsAtUtc is required."];
        else if (endsAtUtc.Value.Offset != TimeSpan.Zero)
            errors["endsAtUtc"] = ["endsAtUtc must be in UTC (offset 00:00)."];

        if (startsAtUtc.HasValue && endsAtUtc.HasValue && endsAtUtc <= startsAtUtc)
            errors["range"] = ["endsAtUtc must be after startsAtUtc."];

        if (string.IsNullOrWhiteSpace(timezone))
            errors["timezone"] = ["timezone is required."];
        else if (!IsValidTimeZone(timezone))
            errors["timezone"] = ["timezone must be a valid IANA timezone identifier."];

        if (capacity is < 0)
            errors["capacity"] = ["capacity must be zero or greater."];

        if (location?.Length > 500)
            errors["location"] = ["location must be 500 characters or fewer."];

        if (meetingUrl?.Length > 1000)
            errors["meetingUrl"] = ["meetingUrl must be 1000 characters or fewer."];

        return errors;
    }

    public static bool IsValidSlug(string value)
    {
        var s = value.Trim();
        if (s.Length is < 3 or > 200) return false;
        foreach (var c in s)
        {
            if (!(char.IsLower(c) || char.IsDigit(c) || c == '-')) return false;
        }
        return s[0] != '-' && s[^1] != '-';
    }

    public static bool IsValidTimeZone(string timezoneId)
    {
        if (string.IsNullOrWhiteSpace(timezoneId))
            return false;

        var timezone = timezoneId.Trim();
        if (timezone.Length > MaxTimeZoneIdLength)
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
        catch (TimeZoneNotFoundException) { return false; }
        catch (InvalidTimeZoneException) { return false; }
    }

    public static void ValidatePaging(int? page, int? pageSize, Dictionary<string, string[]> errors)
    {
        if (page is < 1) errors["page"] = ["page must be 1 or greater."];
        if (pageSize is < 1 or > MaxPageSize) errors["pageSize"] = [$"pageSize must be between 1 and {MaxPageSize}."];
    }

    public static void ValidateSort(string? sort, Dictionary<string, string[]> errors)
    {
        if (!string.IsNullOrWhiteSpace(sort) && !EventSorts.Allowed.Contains(sort.Trim()))
            errors["sort"] = ["sort must be one of: startsAtAsc, startsAtDesc."];
    }

    public static (int Page, int PageSize, string Sort) NormalizePaging(int? page, int? pageSize, string? sort, string defaultSort)
    {
        var normalizedSort = string.IsNullOrWhiteSpace(sort) ? defaultSort : sort.Trim();
        if (!EventSorts.Allowed.Contains(normalizedSort)) normalizedSort = defaultSort;
        return (page.GetValueOrDefault(DefaultPage), pageSize.GetValueOrDefault(DefaultPageSize), normalizedSort);
    }

    public static bool TryParseEventType(string? value, out EventType? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "webinar": result = EventType.Webinar; return true;
            case "live": result = EventType.Live; return true;
            case "meetup": result = EventType.Meetup; return true;
            default: return false;
        }
    }

    public static bool TryParseEventStatus(string? value, out EventStatus? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "draft": result = EventStatus.Draft; return true;
            case "published": result = EventStatus.Published; return true;
            case "cancelled": result = EventStatus.Cancelled; return true;
            case "completed": result = EventStatus.Completed; return true;
            default: return false;
        }
    }

    public static bool TryParseDeliveryMode(string? value, out EventDeliveryMode? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "online": result = EventDeliveryMode.Online; return true;
            case "offline": result = EventDeliveryMode.Offline; return true;
            case "hybrid": result = EventDeliveryMode.Hybrid; return true;
            default: return false;
        }
    }

    public static bool TryParseRegistrationStatus(string? value, out EventRegistrationStatus? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "registered": result = EventRegistrationStatus.Registered; return true;
            case "cancelled": result = EventRegistrationStatus.Cancelled; return true;
            default: return false;
        }
    }

    public static bool TryParseAttendanceStatus(string? value, out EventAttendanceStatus? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (value.Trim().ToLowerInvariant())
        {
            case "pending": result = EventAttendanceStatus.Pending; return true;
            case "attended": result = EventAttendanceStatus.Attended; return true;
            case "no_show":
            case "noshow": result = EventAttendanceStatus.NoShow; return true;
            default: return false;
        }
    }
}
