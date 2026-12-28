using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyBackend.Modules.AiAgent.Infrastructure;

public static class ServiceJwtHelper
{
    public static string MintHs256Token(
        string secret,
        string issuer,
        string audience,
        string subject,
        string tenantId,
        string entitlementTier,
        int ttlSeconds = 60)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(new
        {
            iss = issuer,
            aud = audience,
            sub = subject,
            tenant_id = tenantId,
            entitlement_tier = entitlementTier,
            iat = now,
            exp = now + ttlSeconds
        });

        var headerB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payloadB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var signingInput = $"{headerB64}.{payloadB64}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = hmac.ComputeHash(Encoding.ASCII.GetBytes(signingInput));
        return $"{signingInput}.{Base64UrlEncode(sig)}";
    }

    public static bool TryVerifyHs256Token(
        string token,
        string secret,
        string expectedIssuer,
        out JsonElement claims)
    {
        claims = default;
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        try
        {
            using var headerDoc = JsonDocument.Parse(Base64UrlDecode(parts[0]));
            if (!headerDoc.RootElement.TryGetProperty("alg", out var alg) || alg.GetString() != "HS256")
            {
                return false;
            }

            var signingInput = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var expectedSig = hmac.ComputeHash(signingInput);
            var actualSig = Base64UrlDecode(parts[2]);
            if (!CryptographicOperations.FixedTimeEquals(expectedSig, actualSig))
            {
                return false;
            }

            using var payloadDoc = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = payloadDoc.RootElement.Clone();
            if (!root.TryGetProperty("iss", out var iss) || iss.GetString() != expectedIssuer)
            {
                return false;
            }
            if (root.TryGetProperty("exp", out var exp) && exp.GetInt64() < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                return false;
            }

            claims = root;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string segment)
    {
        var padded = segment.Replace('-', '+').Replace('_', '/');
        padded += (padded.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            _ => ""
        };
        return Convert.FromBase64String(padded);
    }
}
