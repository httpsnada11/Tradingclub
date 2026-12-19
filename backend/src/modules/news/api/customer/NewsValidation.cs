namespace MyBackend.Modules.News.Api.Customer;

internal static class NewsValidation
{
    public const int MaxQueryLength = 80;
    public const int MaxLimit = 50;
    public static readonly HashSet<string> AllowedLangs = new(StringComparer.OrdinalIgnoreCase) { "en", "es" };

    public static Dictionary<string, string[]> ValidateFeed(string? q, int limit, string? lang, string? cursor)
    {
        var errors = new Dictionary<string, string[]>();
        if (q is not null && q.Trim().Length > MaxQueryLength)
            errors["q"] = [$"q must be at most {MaxQueryLength} characters."];
        if (limit is < 1 or > MaxLimit)
            errors["limit"] = [$"limit must be between 1 and {MaxLimit}."];
        if (!IsValidLang(lang))
            errors["lang"] = ["lang must be en or es."];
        if (!IsValidCursor(cursor))
            errors["cursor"] = ["cursor is invalid."];
        return errors;
    }

    public static bool IsValidLang(string? lang) => string.IsNullOrWhiteSpace(lang) || AllowedLangs.Contains(lang.Trim());

    public static bool IsValidCursor(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor)) return true;
        return MyBackend.Modules.News.Application.NewsCursor.TryDecode(cursor, out _, out _);
    }

    public static bool TryParseSince(string? since, out DateTimeOffset value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(since)) return false;
        return DateTimeOffset.TryParse(since, out value);
    }

    public static string NormalizeLang(string? lang)
        => string.Equals(lang?.Trim(), "es", StringComparison.OrdinalIgnoreCase) ? "es" : "en";
}
