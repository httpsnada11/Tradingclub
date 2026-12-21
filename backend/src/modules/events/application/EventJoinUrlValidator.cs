namespace MyBackend.Modules.Events.Application;

/// <summary>
/// Validates customer-facing meeting join URLs before persisting or exposing them.
/// </summary>
public static class EventJoinUrlValidator
{
    public const int MaxLength = 1000;

    /// <summary>
    /// Returns a normalized absolute HTTPS join URL, or <c>null</c> if missing,
    /// malformed, non-HTTPS, too long, or shaped like a host start URL with credentials.
    /// </summary>
    public static string? NormalizeSafeJoinUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var candidate = rawUrl.Trim();
        if (candidate.Length > MaxLength)
        {
            return null;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            return null;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        // Never store or expose Zoom host start URLs or host ZAK tokens as customer join links.
        if (uri.AbsolutePath.StartsWith("/s/", StringComparison.OrdinalIgnoreCase)
            || HasQueryParam(uri.Query, "zak"))
        {
            return null;
        }

        return candidate;
    }

    private static bool HasQueryParam(string query, string name)
    {
        if (string.IsNullOrEmpty(query))
        {
            return false;
        }

        var trimmed = query.TrimStart('?');
        foreach (var pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eqIndex = pair.IndexOf('=');
            var key = eqIndex >= 0 ? pair[..eqIndex] : pair;
            if (string.Equals(Uri.UnescapeDataString(key), name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
