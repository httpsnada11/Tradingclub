using Microsoft.Extensions.Logging.Abstractions;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;
using Xunit;

namespace MyBackend.Tests;

public sealed class NewsSyncFinnhubDedupeTests
{
    [Fact]
    public async Task Same_article_with_utm_params_is_stored_once()
    {
        var store = new InMemoryNewsStore();
        var provider = new FixedProvider([
            new ExternalNewsItem("Reuters", "reuters", null, "Oil rises", null, "Summary", "https://example.com/story?id=1&utm_source=finnhub&utm_medium=rss", null, DateTimeOffset.UtcNow, "markets", ["OIL"], "100"),
            new ExternalNewsItem("Reuters", "reuters", null, "Oil rises", null, "Summary", "https://example.com/story?id=1&utm_campaign=feed#top", null, DateTimeOffset.UtcNow.AddMinutes(1), "markets", ["OIL"], "100"),
        ]);
        var sync = new NewsSyncService(provider, store, NullLogger<NewsSyncService>.Instance);

        var first = await sync.SyncAsync(CancellationToken.None);
        var second = await sync.SyncAsync(CancellationToken.None);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        Assert.Single(store.Items);
    }

    private sealed class FixedProvider(IReadOnlyList<ExternalNewsItem> items) : INewsProvider
    {
        public Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
            => Task.FromResult(items);
    }

    private sealed class InMemoryNewsStore : INewsStore
    {
        public List<NewsItem> Items { get; } = [];
        public List<NewsSource> Sources { get; } = [];

        public Task UpsertSourceAsync(NewsSource source, CancellationToken cancellationToken)
        {
            var existing = Sources.FirstOrDefault(s => string.Equals(s.Handle, source.Handle, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                Sources.Add(source);
            }
            else
            {
                existing.Name = source.Name;
                existing.AvatarUrl = source.AvatarUrl ?? existing.AvatarUrl;
                source.Id = existing.Id;
            }
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NewsSource>> GetEnabledSourcesAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<NewsSource>>(Sources.ToList());

        public Task<bool> ExistsByUrlHashAsync(string urlHash, CancellationToken cancellationToken)
            => Task.FromResult(Items.Any(i => i.UrlHash == urlHash));

        public Task<bool> ExistsByExternalIdAsync(string externalId, CancellationToken cancellationToken)
            => Task.FromResult(Items.Any(i => i.ExternalId == externalId));

        public Task AddItemAsync(NewsItem item, CancellationToken cancellationToken)
        {
            Items.Add(item);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NewsItem>> GetRecentBySourceHandleAsync(string handle, int limit, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<NewsItem>>(Items
                .Where(i => string.Equals(i.Source?.Handle, handle, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(i => i.PublishedAtUtc)
                .Take(limit)
                .ToList());

        public Task SetImageUrlAsync(Guid itemId, string imageUrl, CancellationToken cancellationToken)
        {
            var item = Items.FirstOrDefault(i => i.Id == itemId);
            if (item is not null)
            {
                item.ImageUrl = imageUrl;
            }

            return Task.CompletedTask;
        }

        public Task<NewsItem?> GetItemAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

        public Task<NewsItemPage> GetFeedAsync(NewsPageQuery query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<int> CountNewerThanAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<NewsItemPage> GetSavedAsync(string userId, string? cursor, int limit, string lang, string? query, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> SaveAsync(string userId, Guid newsItemId, DateTimeOffset savedAtUtc, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> UnsaveAsync(string userId, Guid newsItemId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<HashSet<Guid>> GetSavedIdsAsync(string userId, IEnumerable<Guid> itemIds, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
