using System.Security.Cryptography;
using System.Text;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Broker.Infrastructure;

public sealed record GeneratedApiKey(string RawKey, string HashHex, string Prefix);

public static class Mt5ApiKeyHelper
{
    public const string KeyPrefixToken = "tc_mt5_";

    public static GeneratedApiKey Generate()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(24);
        var secretPart = Convert.ToBase64String(randomBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        var rawKey = $"{KeyPrefixToken}{secretPart}";
        var hashHex = HashKey(rawKey);
        var prefix = rawKey[..Math.Min(rawKey.Length, 14)] + "...";
        return new GeneratedApiKey(rawKey, hashHex, prefix);
    }

    public static string HashKey(string rawKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey.Trim()));
        return Convert.ToHexStringLower(bytes);
    }

    public static bool FixedTimeHashEquals(string expectedHex, string providedHex)
    {
        if (expectedHex.Length != providedHex.Length)
        {
            return false;
        }
        var a = Encoding.ASCII.GetBytes(expectedHex);
        var b = Encoding.ASCII.GetBytes(providedHex);
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    /// <summary>
    /// Reads Bearer MT5 API key using SensitiveHeaders so AuthMiddleware redaction never breaks bridge auth.
    /// </summary>
    public static string? ExtractBearerKey(HttpContext context)
    {
        var header = SensitiveHeaders.Get(context, "Authorization");
        if (string.IsNullOrWhiteSpace(header)
            || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var token = header["Bearer ".Length..].Trim();
        return string.IsNullOrEmpty(token) || !token.StartsWith(KeyPrefixToken, StringComparison.Ordinal)
            ? null
            : token;
    }
}
