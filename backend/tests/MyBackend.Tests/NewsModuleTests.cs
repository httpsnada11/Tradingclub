using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MyBackend.Data;
using MyBackend.Modules.Dashboard.Infrastructure;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Contracts;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Modules.News.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class NewsModuleTests
{
    private readonly string _dbName = "news-module-" + Guid.NewGuid();

    [Fact]
    public async Task Sync_dedupes_by_canonical_url_hash()
    {
        using var db = NewDb();
        var store = new EfNewsStore(new TestDbContextFactory(_dbName));
        var provider = new FixedProvider(new[]
        {
            Item("https://EXAMPLE.com/a/?b=1#frag"),
            Item("https://example.com/a?b=1") // same canonical URL
        });
        var sync = new NewsSyncService(provider, store, NullLogger<NewsSyncService>.Instance);

        var first = await sync.SyncAsync(CancellationToken.None);
        var second = await sync.SyncAsync(CancellationToken.None);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        Assert.Equal(1, await db.Set<MyBackend.Modules.News.Domain.NewsItem>().CountAsync());
    }

    [Fact]
    public async Task Dashboard_uses_INewsQuery_adapter()
    {
        var query = new FakeNewsQuery();
        var adapter = new NewsQueryTickerProvider(query);

        var headlines = await adapter.GetHeadlinesAsync(5, CancellationToken.None);

        Assert.Equal(1, query.Calls);
        Assert.Single(headlines);
        Assert.Equal("Hello", headlines[0].Title);
        Assert.Equal("Reuters", headlines[0].Source);
    }

    private AppDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;
        return new AppDbContext(options);
    }

    private static ExternalNewsItem Item(string url) => new(
        "Investing", "investing", null, "Title", null, "Summary", url, null, DateTimeOffset.UtcNow, "forex", new[] { "EURUSD" });

    private sealed class FixedProvider(IReadOnlyList<ExternalNewsItem> items) : INewsProvider
    {
        public Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
            => Task.FromResult(items);
    }

    private sealed class FakeNewsQuery : INewsQuery
    {
        public int Calls { get; private set; }
        public Task<IReadOnlyList<NewsHeadlineSummary>> LatestHeadlinesAsync(int count, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<NewsHeadlineSummary>>(new[] { new NewsHeadlineSummary("Hello", "Reuters", "https://example.com", DateTimeOffset.UtcNow) });
        }
    }
}
