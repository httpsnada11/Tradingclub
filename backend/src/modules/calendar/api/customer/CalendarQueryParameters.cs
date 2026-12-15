namespace MyBackend.Modules.Calendar.Api.Customer;

public sealed class CalendarEventsQuery
{
    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public string? Impact { get; init; }

    public string? Currency { get; init; }

    public string? Lang { get; init; }
}

public sealed class CalendarDaysQuery
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Tz { get; init; }
}
