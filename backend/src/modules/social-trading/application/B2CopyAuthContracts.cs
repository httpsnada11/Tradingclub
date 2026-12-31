using System.Text.Json.Serialization;

namespace MyBackend.Modules.SocialTrading.Application;

public sealed record B2CopyAuthRequest
{
    [JsonPropertyName("account_id")]
    public string AccountId { get; init; } = string.Empty;

    [JsonPropertyName("secret_key")]
    public string SecretKey { get; init; } = string.Empty;

    [JsonPropertyName("investment_platform_id")]
    public string InvestmentPlatformId { get; init; } = string.Empty;
}

public sealed record B2CopyAuthResult(
    B2CopyAuthResultKind Kind,
    int? UpstreamStatusCode,
    string? Url,
    string? SafeErrorCode);

public enum B2CopyAuthResultKind
{
    Success,
    UpstreamError,
    Timeout,
    BadResponse
}
