namespace MyBackend.Modules.Events.Domain;

public enum EventType
{
    Webinar,
    Live,
    Meetup
}

public enum EventStatus
{
    Draft,
    Published,
    Cancelled,
    Completed
}

public enum EventDeliveryMode
{
    Online,
    Offline,
    Hybrid
}

public enum EventRegistrationStatus
{
    Registered,
    Cancelled
}

public enum EventAttendanceStatus
{
    Pending,
    Attended,
    NoShow
}

public static class EventSorts
{
    public const string StartsAtAsc = "startsAtAsc";
    public const string StartsAtDesc = "startsAtDesc";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        StartsAtAsc,
        StartsAtDesc
    };
}
