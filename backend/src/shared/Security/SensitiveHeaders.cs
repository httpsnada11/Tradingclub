using Microsoft.Extensions.Primitives;

namespace MyBackend.Shared.Security;

public static class SensitiveHeaders
{
    public const string RedactedValue = "[REDACTED]";
    private const string CapturedPrefix = "calendar.redacted.";

    public static readonly string[] Names =
    [
        "Authorization",
        "X-Calendar-Api-Key",
        "Cookie",
        "Set-Cookie",
    ];

    public static void CaptureAndRedact(HttpContext context, params string[] additionalNames)
    {
        foreach (var name in Names.Concat(additionalNames).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!context.Request.Headers.TryGetValue(name, out var value))
            {
                continue;
            }

            var raw = value.ToString();
            if (string.Equals(raw, RedactedValue, StringComparison.Ordinal))
            {
                continue;
            }

            context.Items[CapturedPrefix + name] = raw;
            context.Request.Headers[name] = RedactedValue;
        }
    }

    public static string? Get(HttpContext context, string name)
    {
        var key = CapturedPrefix + name;
        if (context.Items.TryGetValue(key, out var captured)
            && captured is string value
            && !string.IsNullOrWhiteSpace(value)
            && !string.Equals(value, RedactedValue, StringComparison.Ordinal))
        {
            return value;
        }

        var item = context.Items.FirstOrDefault(kv =>
            kv.Key is string k
            && k.StartsWith(CapturedPrefix, StringComparison.Ordinal)
            && k.EndsWith(name, StringComparison.OrdinalIgnoreCase)
            && kv.Value is string s
            && !string.IsNullOrWhiteSpace(s)
            && !string.Equals(s, RedactedValue, StringComparison.Ordinal));
        if (item.Value is string found)
        {
            return found;
        }

        if (context.Request.Headers.TryGetValue(name, out var header))
        {
            var raw = header.ToString();
            if (!string.Equals(raw, RedactedValue, StringComparison.Ordinal))
            {
                return raw;
            }
        }

        return null;
    }
}
