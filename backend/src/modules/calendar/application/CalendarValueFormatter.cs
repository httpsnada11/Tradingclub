using System.Globalization;

namespace MyBackend.Modules.Calendar.Application;

/// <summary>
/// Formats raw MetaQuotes values using the event digits, multiplier and unit.
/// Values are stored as real numbers (the bridge divides MQL5's 10^6-scaled
/// fields before posting), so the multiplier is used as a display suffix.
/// </summary>
public static class CalendarValueFormatter
{
    public const int MaxDigits = 10;

    public static string? Format(decimal? value, int digits, long multiplier, string? unit)
    {
        if (value is null)
        {
            return null;
        }

        var safeDigits = Math.Clamp(digits, 0, MaxDigits);
        var number = value.Value.ToString(
            safeDigits == 0 ? "F0" : $"F{safeDigits}",
            CultureInfo.InvariantCulture);

        return number + MultiplierSuffix(multiplier) + UnitSuffix(unit);
    }

    public static string? DisplayUnit(long multiplier, string? unit)
    {
        var suffix = MultiplierSuffix(multiplier) + UnitSuffix(unit);
        return string.IsNullOrEmpty(suffix) ? null : suffix;
    }

    public static string MultiplierSuffix(long multiplier) => multiplier switch
    {
        1_000 => "K",
        1_000_000 => "M",
        1_000_000_000 => "B",
        1_000_000_000_000 => "T",
        _ => string.Empty,
    };

    private static string UnitSuffix(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return string.Empty;
        }

        return unit.Trim().ToLowerInvariant() switch
        {
            "percent" or "percentage" or "%" => "%",
            "usd" => " USD",
            "hour" or "hours" => "h",
            "currency" or "none" or "index" or "job" or "jobs" or "people" or "mortgage"
                or "vote" or "barrel" or "position" or "building" or "rig" or "cubicfeet" => string.Empty,
            _ => string.Empty,
        };
    }
}
