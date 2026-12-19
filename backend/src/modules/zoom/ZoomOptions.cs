namespace MyBackend.Modules.Zoom;

public sealed class ZoomOptions
{
    public const string SectionName = "Zoom";

    public string AccountId { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string TokenUrl { get; set; } = "https://oauth.zoom.us/v2/token";

    public string ApiBaseUrl { get; set; } = "https://api.zoom.us/v2";

    public string UserId { get; set; } = "me";

    public int ApiTimeoutSeconds { get; set; } = 30;

    public int TokenExpiryBufferSeconds { get; set; } = 60;
}
