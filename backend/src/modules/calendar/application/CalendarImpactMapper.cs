using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

/// <summary>
/// Maps MQL5 calendar importance to the module's three-level impact model.
/// MQL5 "none" is deliberately mapped to low; flip this constant to reject/drop
/// those events instead.
/// </summary>
public static class CalendarImpactMapper
{
    public const bool MapNoneToLow = true;

    public static bool TryMap(string? value, out EconomicImpact impact)
    {
        impact = EconomicImpact.Low;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "none":
                return MapNoneToLow;
            case "low":
                impact = EconomicImpact.Low;
                return true;
            case "moderate":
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

    public static string ToWire(EconomicImpact impact) => impact switch
    {
        EconomicImpact.High => "high",
        EconomicImpact.Medium => "medium",
        _ => "low",
    };
}
