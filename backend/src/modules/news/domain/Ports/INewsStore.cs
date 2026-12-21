using MyBackend.Modules.News.Domain;

namespace MyBackend.Modules.News.Domain.Ports;

public sealed record NewsItemPage(IReadOnlyList<NewsItem> Items, string? NextCursor);
public sealed record NewsPageQuery(string? Category, string? Query, string? Cursor, int Limit, string Lang);

public interface INewsStore
{
    Task UpsertSourceAsync(NewsSource source, CancellationToken cancellationToken);
    Task<IReadOnlyList<NewsSource>> GetEnabledSourcesAsync(CancellationToken cancellationToken);
    Task<bool> ExistsByUrlHashAsync(string urlHash, CancellationToken cancellationToken);
    Task<bool> ExistsByExternalIdAsync(string externalId, CancellationToken cancellationToken);
    Task AddItemAsync(NewsItem item, CancellationToken cancellationToken);
    Task<IReadOnlyList<NewsItem>> GetRecentBySourceHandleAsync(string handle, int limit, CancellationToken cancellationToken);
    Task SetImageUrlAsync(Guid itemId, string imageUrl, CancellationToken cancellationToken);
    Task<NewsItem?> GetItemAsync(Guid id, CancellationToken cancellationToken);
    Task<NewsItemPage> GetFeedAsync(NewsPageQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<int> CountNewerThanAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
    Task<NewsItemPage> GetSavedAsync(string userId, string? cursor, int limit, string lang, string? query, CancellationToken cancellationToken);
    Task<bool> SaveAsync(string userId, Guid newsItemId, DateTimeOffset savedAtUtc, CancellationToken cancellationToken);
    Task<bool> UnsaveAsync(string userId, Guid newsItemId, CancellationToken cancellationToken);
    Task<HashSet<Guid>> GetSavedIdsAsync(string userId, IEnumerable<Guid> itemIds, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
