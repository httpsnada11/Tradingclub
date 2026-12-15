using System.Globalization;
using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

public static class CalendarIngestValidator
{
    public const int MaxTitleLength = 300;
    public const int MaxCountryLength = 120;
    public const int MaxUnitLength = 40;
    public const int MaxPeriodLength = 40;
    private const decimal MaxAbsoluteValue = 1_000_000_000_000_000m;

    public static bool TryCreate(
        CalendarEventInput input,
        CalendarOptions options,
        DateTimeOffset now,
        out CalendarStoredEvent? stored,
        out IReadOnlyList<string> errors)
    {
        var messages = new List<string>();
        stored = null;

        var startsAtUtc = input.StartsAtUtc == default
            ? now
            : input.StartsAtUtc.ToUniversalTime();

        if (input.SourceEventId <= 0)
        {
            messages.Add("sourceEventId must be positive.");
        }

        if (input.SourceValueId <= 0)
        {
            messages.Add("sourceValueId must be positive.");
        }

        var earliest = now.UtcDateTime.AddDays(-Math.Max(0, options.Ingest.PastWindowDays));
        var latest = now.UtcDateTime.AddDays(Math.Max(0, options.Ingest.FutureWindowDays));
        if (input.StartsAtUtc == default || startsAtUtc.UtcDateTime < earliest || startsAtUtc.UtcDateTime > latest)
        {
            messages.Add("startsAtUtc is outside the accepted window.");
        }

        var country = input.Country?.Trim();
        if (string.IsNullOrWhiteSpace(country) || country.Length > MaxCountryLength)
        {
            messages.Add($"country is required and must be at most {MaxCountryLength} characters.");
        }

        var currency = input.Currency?.Trim().ToUpperInvariant();
        if (currency is null || currency.Length != 3 || !currency.All(IsAsciiLetter))
        {
            messages.Add("currency must be a three-letter code.");
        }

        var titleEn = NormalizeText(input.TitleEn);
        if (titleEn is null || titleEn.Length > MaxTitleLength)
        {
            messages.Add($"titleEn is required and must be at most {MaxTitleLength} characters.");
        }

        var titleEs = NormalizeText(input.TitleEs) ?? CalendarTitleTranslations.Translate(titleEn);
        if (titleEs is { Length: > MaxTitleLength })
        {
            messages.Add($"titleEs must be at most {MaxTitleLength} characters.");
        }

        if (!CalendarImpactMapper.TryMap(input.Impact, out var impact))
        {
            messages.Add("impact must be none, low, moderate or high.");
        }

        var unit = NormalizeText(input.Unit)?.ToLowerInvariant();
        if (unit is { Length: > MaxUnitLength })
        {
            messages.Add($"unit must be at most {MaxUnitLength} characters.");
        }

        if (input.Multiplier is not (1 or 1_000 or 1_000_000 or 1_000_000_000 or 1_000_000_000_000))
        {
            messages.Add("multiplier must be 1, 1000, 1000000, 1000000000 or 1000000000000.");
        }

        if (input.Digits is < 0 or > CalendarValueFormatter.MaxDigits)
        {
            messages.Add($"digits must be between 0 and {CalendarValueFormatter.MaxDigits}.");
        }

        if (AnyTooLarge(input.Forecast, input.Previous, input.Actual, input.RevisedPrevious))
        {
            messages.Add("one or more values are too large.");
        }

        if (input.LastChangeId < 0)
        {
            messages.Add("lastChangeId cannot be negative.");
        }

        if (!CalendarActualOutcomeMapper.TryMap(input.ActualOutcome, out var actualOutcome))
        {
            messages.Add("actualOutcome must be none, positive or negative.");
        }

        var period = NormalizePeriod(input.Period);
        if (period is { Length: > MaxPeriodLength })
        {
            messages.Add($"period must be at most {MaxPeriodLength} characters.");
        }

        if (messages.Count > 0)
        {
            errors = messages;
            return false;
        }

        stored = new CalendarStoredEvent(
            input.SourceEventId,
            input.SourceValueId,
            startsAtUtc,
            country!,
            currency!,
            titleEn!,
            titleEs,
            impact,
            unit,
            input.Multiplier,
            input.Digits,
            input.Forecast,
            input.Previous,
            input.Actual,
            input.RevisedPrevious,
            input.LastChangeId,
            now.ToUniversalTime(),
            actualOutcome,
            period);

        errors = [];
        return true;
    }

    private static bool AnyTooLarge(params decimal?[] values)
        => values.Any(value => value is not null && Math.Abs(value.Value) > MaxAbsoluteValue);

    private static bool IsAsciiLetter(char value)
        => value is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

    private static string? NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? NormalizePeriod(string? value)
    {
        var normalized = NormalizeText(value);
        if (normalized is null)
        {
            return null;
        }

        // MQL5 default "1970.01.01 00:00:00" means unknown period.
        if (DateTime.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            && date.Year <= 1971)
        {
            return null;
        }

        return normalized;
    }
}

