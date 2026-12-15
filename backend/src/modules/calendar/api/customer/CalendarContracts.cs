using System.Globalization;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Api.Customer;

public sealed record CalendarTitleDto(string En, string Es);

public sealed record CalendarEventDto(
    string Id,
    DateTime StartsAtUtc,
    string Currency,
    string Country,
    CalendarTitleDto Title,
    string Impact,
    string? Forecast,
    string? Previous,
    string? Actual,
    string? Unit,
    string ActualOutcome,
    string? Period);

public sealed record CalendarDayDto(string Date, int Low, int Medium, int High, int Total);

public sealed record CalendarStatusDto(DateTime? LastReceivedUtc, bool Stale);

public static class CalendarMappings
{
    public static CalendarEventDto ToDto(this EconomicEvent item) =>
        new(
            item.Id,
            item.StartsAtUtc.UtcDateTime,
            item.Currency,
            item.Country,
            new CalendarTitleDto(item.Title.En, item.Title.Es),
            ToWire(item.Impact),
            item.Forecast,
            item.Previous,
            item.Actual,
            item.Unit,
            ToWire(item.ActualOutcome),
            item.Period);

    public static CalendarDayDto ToDto(this CalendarDayCount item) =>
        new(
            item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            item.Low,
            item.Medium,
            item.High,
            item.Total);

    public static string ToWire(EconomicImpact impact) => impact switch
    {
        EconomicImpact.High => "high",
        EconomicImpact.Medium => "medium",
        _ => "low",
    };

    public static string ToWire(CalendarActualOutcome outcome) => outcome switch
    {
        CalendarActualOutcome.Positive => "positive",
        CalendarActualOutcome.Negative => "negative",
        _ => "none",
    };

    public static bool TryParseImpact(string? value, out EconomicImpact? impact)
    {
        impact = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "low":
                impact = EconomicImpact.Low;
                return true;
            case "medium":
                impact = EconomicImpact.Medium;
                return true;
            case "high":
                impact = EconomicImpact.High;
                return true;
            default:
                return false;
        }
    }
}
