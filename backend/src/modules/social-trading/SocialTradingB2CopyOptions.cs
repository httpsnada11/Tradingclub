namespace MyBackend.Modules.SocialTrading;

public sealed class SocialTradingB2CopyOptions
{
    public const string SectionName = "SocialTrading:B2Copy";

    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string InvestmentPlatformId { get; set; } = string.Empty;
    public string AllowedHost { get; set; } = string.Empty;
    public string[] AllowedBrokerServers { get; set; } = [];
    public string OwnershipCheck { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
    public int RateLimitPerMinute { get; set; } = 20;

    public bool IsConfigured()
    {
        if (!Enabled) return false;
        if (string.IsNullOrWhiteSpace(SecretKey)) return false;
        if (string.IsNullOrWhiteSpace(InvestmentPlatformId)) return false;
        if (string.IsNullOrWhiteSpace(AllowedHost)) return false;
        if (AllowedBrokerServers is null || AllowedBrokerServers.Length == 0) return false;
        if (AllowedBrokerServers.All(string.IsNullOrWhiteSpace)) return false;
        if (!IsValidBaseUrl(BaseUrl)) return false;
        if (!IsValidAllowedHost(AllowedHost)) return false;
        return true;
    }

    public int EffectiveTimeoutSeconds() => Math.Clamp(TimeoutSeconds <= 0 ? 5 : TimeoutSeconds, 2, 15);

    public int EffectiveRateLimitPerMinute() => Math.Clamp(RateLimitPerMinute <= 0 ? 20 : RateLimitPerMinute, 1, 200);

    public bool IsOwnershipCheckDisabled() =>
        string.Equals(OwnershipCheck?.Trim(), "Disabled", StringComparison.OrdinalIgnoreCase);

    public static bool IsValidBaseUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (!string.IsNullOrEmpty(uri.Fragment)) return false;
        return true;
    }

    public static bool IsValidAllowedHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var host = value.Trim().TrimEnd('.');
        if (host.Length == 0) return false;
        // bare hostname only: no scheme, port, path, userinfo
        if (host.Contains("://", StringComparison.Ordinal)) return false;
        if (host.Contains('/') || host.Contains('?') || host.Contains('#') || host.Contains('@') || host.Contains(':')) return false;
        if (host.Contains(' ')) return false;
        return Uri.CheckHostName(host) != UriHostNameType.Unknown;
    }

    public static string NormalizeHost(string? value) => (value ?? string.Empty).Trim().TrimEnd('.');

    public static string BuildGetAuthUrl(string baseUrl)
        => new Uri(new Uri(baseUrl.Trim(), UriKind.Absolute), "/api/v1/standalone/auth/getAuthUrl").AbsoluteUri;
}
