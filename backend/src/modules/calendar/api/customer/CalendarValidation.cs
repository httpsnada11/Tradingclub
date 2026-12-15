using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Api.Customer;

/// <summary>
/// Query validation for the customer calendar API. Kept in the API layer so the
/// HTTP rules (range limits, enums, IANA time zones) never leak into the domain.
/// </summary>
public static class CalendarValidation
{
    public const int MaxRangeDays = 14;
    private const int MaxTimeZoneIdLength = 64;

    public static Dictionary<string, string[]> ValidateEventsRange(
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        var errors = new Dictionary<string, string[]>();

        if (from is null)
        {
            errors["from"] = new[] { "from is required." };
        }

        if (to is null)
        {
            errors["to"] = new[] { "to is required." };
        }

        if (from is not null && to is not null)
        {
            if (from > to)
            {
                errors["range"] = new[] { "from must be earlier than or equal to to." };
            }
            else if (to - from > TimeSpan.FromDays(MaxRangeDays))
            {
                errors["range"] = new[] { $"The range cannot exceed {MaxRangeDays} days." };
            }
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateDaysRange(DateOnly? from, DateOnly? to)
    {
        var errors = new Dictionary<string, string[]>();

        if (from is null)
        {
            errors["from"] = new[] { "from is required." };
        }

        if (to is null)
        {
            errors["to"] = new[] { "to is required." };
        }

        if (from is not null && to is not null)
        {
            if (from > to)
            {
                errors["range"] = new[] { "from must be earlier than or equal to to." };
            }
            else if (to.Value.DayNumber - from.Value.DayNumber + 1 > MaxRangeDays)
            {
                errors["range"] = new[] { $"The range cannot exceed {MaxRangeDays} days." };
            }
        }

        return errors;
    }

    public static bool IsValidCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return true;
        }

        var value = currency.Trim();
        if (string.Equals(value, CalendarService.GlobalCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return value.Length == 3 && value.All(char.IsLetter);
    }

    public static bool IsValidLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return true;
        }

        return language.Trim().ToLowerInvariant() is "en" or "es";
    }

    public static bool TryResolveTimeZone(string? timeZoneId, out TimeZoneInfo timeZone)
    {
        timeZone = TimeZoneInfo.Utc;

        if (string.IsNullOrWhiteSpace(timeZoneId) || timeZoneId.Length > MaxTimeZoneIdLength)
        {
            return false;
        }

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    public static bool TryParseImpact(string? value, out EconomicImpact? impact) =>
        CalendarMappings.TryParseImpact(value, out impact);
}
