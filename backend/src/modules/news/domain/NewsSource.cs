namespace MyBackend.Modules.News.Domain;

public sealed class NewsSource
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Handle { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public bool Enabled { get; set; } = true;
}
