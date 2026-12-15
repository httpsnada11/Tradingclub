using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Domain;

public enum EconomicImpact
{
    Low,
    Medium,
    High,
}

public enum CalendarActualOutcome
{
    None,
    Positive,
    Negative,
}

/// <summary>
/// Localised event title. The calendar ships English and Spanish content; the
/// HTTP layer returns both so the client can switch language without a round-trip.
/// </summary>
public sealed record LocalizedText(string En, string Es);

/// <summary>
/// Domain model owned by the calendar module. It is never returned directly from
/// an endpoint; the customer API maps it to its own DTOs.
/// </summary>
public sealed record EconomicEvent(
    string Id,
    DateTimeOffset StartsAtUtc,
    string Currency,
    string Country,
    LocalizedText Title,
    EconomicImpact Impact,
    string? Forecast,
    string? Previous,
    string? Actual,
    string? Unit,
    CalendarActualOutcome ActualOutcome = CalendarActualOutcome.None,
    string? Period = null);
