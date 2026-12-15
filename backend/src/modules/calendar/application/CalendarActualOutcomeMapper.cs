using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

public static class CalendarActualOutcomeMapper
{
    public static bool TryMap(string? value, out CalendarActualOutcome outcome)
    {
        outcome = CalendarActualOutcome.None;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "none":
            case "na":
            case "neutral":
            case "unknown":
                outcome = CalendarActualOutcome.None;
                return true;
            case "positive":
            case "better":
            case "good":
                outcome = CalendarActualOutcome.Positive;
                return true;
            case "negative":
            case "worse":
            case "bad":
                outcome = CalendarActualOutcome.Negative;
                return true;
            default:
                return false;
        }
    }

    public static string ToWire(CalendarActualOutcome outcome) => outcome switch
    {
        CalendarActualOutcome.Positive => "positive",
        CalendarActualOutcome.Negative => "negative",
        _ => "none",
    };
}
