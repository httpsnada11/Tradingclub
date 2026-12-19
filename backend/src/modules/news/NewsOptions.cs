namespace MyBackend.Modules.News;

public sealed class NewsOptions
{
    public const string SectionName = "News";

    public string Provider { get; set; } = "Mock";
    public int SyncIntervalSeconds { get; set; } = 300;
    public bool ShowImages { get; set; } = true;
    public int MaxPageSize { get; set; } = 50;
    public FinnhubNewsOptions Finnhub { get; set; } = new();
}

public sealed class FinnhubNewsOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string[] Categories { get; set; } = ["general", "forex", "crypto"];
    public string BaseUrl { get; set; } = "https://finnhub.io/api/v1/";
    public int TimeoutSeconds { get; set; } = 10;
    public int MaxResponseBytes { get; set; } = 2 * 1024 * 1024;
}
