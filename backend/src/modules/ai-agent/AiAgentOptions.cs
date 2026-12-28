namespace MyBackend.Modules.AiAgent;

public sealed class AiAgentOptions
{
    public const string SectionName = "AiService";

    public string BaseUrl { get; set; } = "http://localhost:8080";
    public string ServiceJwtSecret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "xmarkets-core-api";
    public string Audience { get; set; } = "xmarkets-ai-runtime";
    public string PythonIssuer { get; set; } = "xmarkets-ai-runtime";
    public string DefaultTenantId { get; set; } = "xmarkets-default";
    public int RequestTimeoutSeconds { get; set; } = 60;
}
