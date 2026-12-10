namespace MyBackend.Modules.Dashboard.Domain;

public enum EventMode
{
    Online,
    YouTube,
}

public sealed record UpcomingEvent(
    string Id,
    DateOnly Date,
    IReadOnlyList<string> Tags,
    string Title,
    TimeOnly StartTime,
    EventMode Mode,
    string ActionLabel,
    string ActionUrl);
