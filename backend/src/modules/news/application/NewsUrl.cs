using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MyBackend.Modules.News.Application;

public static partial class NewsUrl
{
    public static string CanonicalHash(string url)
    {
        var canonical = Canonicalize(url);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string Canonicalize(string url)
    {
        var uri = new Uri(url.Trim(), UriKind.Absolute);
        var builder = new UriBuilder(uri)
        {
            Scheme = uri.Scheme.ToLowerInvariant(),
            Host = uri.Host.ToLowerInvariant(),
            Fragment = string.Empty
        };

        if ((builder.Scheme == "https" && builder.Port == 443) || (builder.Scheme == "http" && builder.Port == 80))
            builder.Port = -1;

        var path = builder.Path;
        if (path.Length > 1) path = path.TrimEnd('/');
        builder.Path = path;

        var query = uri.Query.TrimStart('?');
        if (string.IsNullOrWhiteSpace(query))
        {
            builder.Query = string.Empty;
            return builder.Uri.ToString();
        }

        var kept = new List<(string Key, string Value)>();
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = pair.Split('=', 2);
            var rawKey = parts[0];
            var rawValue = parts.Length > 1 ? parts[1] : string.Empty;
            var key = Uri.UnescapeDataString(rawKey);
            if (IsTrackingParam(key)) continue;
            kept.Add((key, rawValue));
        }

        kept.Sort((a, b) =>
        {
            var keyCompare = string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            return keyCompare != 0 ? keyCompare : string.Compare(a.Value, b.Value, StringComparison.Ordinal);
        });

        builder.Query = string.Join("&", kept.Select(p => $"{Uri.EscapeDataString(p.Key)}={p.Value}"));
        return builder.Uri.ToString();
    }

    public static bool IsSafeHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
    }

    public static bool IsSafeHttpsUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps;
    }

    public static bool IsAllowedImageUrl(string? url, IReadOnlyCollection<string> allowlist)
    {
        if (!IsSafeHttpUrl(url)) return false;
        if (allowlist.Count == 0) return true;
        var uri = new Uri(url!, UriKind.Absolute);
        return allowlist.Any(host => string.Equals(host.Trim(), uri.Host, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsTrackingParam(string key)
    {
        if (key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)) return true;
        return key.Equals("fbclid", StringComparison.OrdinalIgnoreCase)
            || key.Equals("gclid", StringComparison.OrdinalIgnoreCase)
            || key.Equals("mc_cid", StringComparison.OrdinalIgnoreCase)
            || key.Equals("mc_eid", StringComparison.OrdinalIgnoreCase)
            || key.Equals("ref", StringComparison.OrdinalIgnoreCase)
            || key.Equals("ref_src", StringComparison.OrdinalIgnoreCase)
            || key.Equals("igshid", StringComparison.OrdinalIgnoreCase)
            || key.Equals("mkt_tok", StringComparison.OrdinalIgnoreCase);
    }
}
