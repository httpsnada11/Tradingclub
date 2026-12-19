namespace MyBackend.Modules.News.Domain.Ports;

public interface INewsCoverSource
{
    /// <summary>
    /// Returns normalized title to cover image URL, or null when the feed is
    /// disabled or unavailable for this run (enrichment is then skipped).
    /// </summary>
    Task<IReadOnlyDictionary<string, string>?> GetCoversAsync(CancellationToken cancellationToken);
}
