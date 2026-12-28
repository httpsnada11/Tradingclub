namespace MyBackend.Modules.News.Application;

public static class NewsImage
{
    public static bool IsGeneric(string? imageUrl, IReadOnlyCollection<string> genericPatterns)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return true;
        }

        return genericPatterns.Any(pattern =>
            !string.IsNullOrWhiteSpace(pattern)
            && imageUrl.Contains(pattern.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsAllowedCover(string? imageUrl, IReadOnlyCollection<string> allowedHosts)
    {
        if (!Uri.TryCreate(imageUrl?.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return allowedHosts.Any(host =>
            !string.IsNullOrWhiteSpace(host)
            && string.Equals(host.Trim(), uri.Host, StringComparison.OrdinalIgnoreCase));
    }
}
