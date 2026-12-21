using System.Net;
using System.Security;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.News;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Modules.News.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class NewsRssEnrichmentTests
{
    private const string GenericImage = "https://static2.finnhub.io/file/publicdatany/hmpimage/cointelegraph.webp";
    private const string RssCover = "https://s3-images.ctmedia.io/media/content/cover.jpg";

    private readonly string _databaseName = "news-rss-" + Guid.NewGuid();

    [Fact]
    public void Normalize_title_handles_curly_quotes_dashes_and_punctuation()
    {
        var normalized = NewsTitle.Normalize("Bitcoin’s ‘big’ move – what’s next?");

        Assert.Equal("bitcoin s big move what s next", normalized);
    }

    [Fact]
    public async Task Sync_replaces_generic_cointelegraph_image_with_rss_cover()
    {
        const string title = "Bitcoin rallies past resistance";
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Xml(Feed((title, RssCover))));
        var options = DefaultOptions();
        var sync = CreateSync(
            [Item(title, GenericImage)],
            handler,
            options,
            new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(RssCover, stored.ImageUrl);
    }

    [Fact]
    public async Task Sync_does_not_overwrite_a_real_story_image()
    {
        const string title = "Bitcoin rallies past resistance";
        const string realImage = "https://images.example.com/story.jpg";
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Xml(Feed((title, RssCover))));
        var options = DefaultOptions();
        var sync = CreateSync([Item(title, realImage)], handler, options, new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(realImage, stored.ImageUrl);
    }

    [Fact]
    public async Task Sync_leaves_item_unchanged_when_no_rss_title_matches()
    {
        var handler = new StubHttpMessageHandler(
            _ => StubHttpMessageHandler.Xml(Feed(("Another headline", RssCover))));
        var options = DefaultOptions();
        var sync = CreateSync(
            [Item("Bitcoin rallies past resistance", GenericImage)],
            handler,
            options,
            new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(GenericImage, stored.ImageUrl);
    }

    [Fact]
    public async Task Rss_source_rejects_http_cover_urls()
    {
        const string title = "Bitcoin rallies past resistance";
        var handler = new StubHttpMessageHandler(
            _ => StubHttpMessageHandler.Xml(Feed((title, "http://s3-images.ctmedia.io/media/content/cover.jpg"))));
        var options = DefaultOptions();
        var sync = CreateSync([Item(title, GenericImage)], handler, options, new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(GenericImage, stored.ImageUrl);
    }

    [Fact]
    public async Task Rss_source_rejects_hosts_outside_the_allowlist()
    {
        const string title = "Bitcoin rallies past resistance";
        var handler = new StubHttpMessageHandler(
            _ => StubHttpMessageHandler.Xml(Feed((title, "https://evil.example.com/cover.jpg"))));
        var options = DefaultOptions();
        var sync = CreateSync([Item(title, GenericImage)], handler, options, new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(GenericImage, stored.ImageUrl);
    }

    [Fact]
    public async Task Feed_failure_does_not_break_the_sync()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Status(HttpStatusCode.Forbidden));
        var options = DefaultOptions();
        var sync = CreateSync(
            [Item("Bitcoin rallies past resistance", GenericImage)],
            handler,
            options,
            new TestClock());

        var added = await sync.SyncAsync(CancellationToken.None);

        Assert.Equal(1, added);
        using var db = NewDb();
        var stored = Assert.Single(await db.Set<NewsItem>().ToListAsync());
        Assert.Equal(GenericImage, stored.ImageUrl);
    }

    [Fact]
    public async Task Parsed_feed_is_cached_for_ten_minutes()
    {
        const string title = "Bitcoin rallies past resistance";
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Xml(Feed((title, RssCover))));
        var options = DefaultOptions();
        var clock = new TestClock();
        var source = CreateSource(handler, options, clock);
        var store = new EfNewsStore(new TestDbContextFactory(_databaseName));
        var provider = new FixedProvider([Item(title, GenericImage)]);
        var sync = new NewsSyncService(
            provider,
            store,
            NullLogger<NewsSyncService>.Instance,
            source,
            Options.Create(options));

        await sync.SyncAsync(CancellationToken.None);
        await sync.SyncAsync(CancellationToken.None);

        Assert.Single(handler.Requests);

        clock.UtcNow = clock.UtcNow.AddMinutes(11);
        await sync.SyncAsync(CancellationToken.None);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Sync_enriches_a_stored_generic_image_even_when_provider_no_longer_returns_it()
    {
        const string title = "Bitcoin rallies past resistance";
        var url = "https://cointelegraph.com/news/stored-story";

        using (var db = NewDb())
        {
            var source = new NewsSource
            {
                Id = Guid.NewGuid(),
                Name = "Cointelegraph",
                Handle = "cointelegraph",
                Enabled = true
            };
            db.Set<NewsSource>().Add(source);
            db.Set<NewsItem>().Add(new NewsItem
            {
                Id = Guid.NewGuid(),
                SourceId = source.Id,
                TitleEn = title,
                Url = url,
                UrlHash = NewsUrl.CanonicalHash(url),
                ImageUrl = GenericImage,
                PublishedAtUtc = DateTimeOffset.UtcNow,
                Category = "crypto",
                Tickers = ["BTC"]
            });
            await db.SaveChangesAsync();
        }

        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Xml(Feed((title, RssCover))));
        var options = DefaultOptions();
        var sync = CreateSync([], handler, options, new TestClock());

        await sync.SyncAsync(CancellationToken.None);

        using var assertDb = NewDb();
        var stored = Assert.Single(await assertDb.Set<NewsItem>().ToListAsync());
        Assert.Equal(RssCover, stored.ImageUrl);
    }

    private NewsSyncService CreateSync(
        IReadOnlyList<ExternalNewsItem> items,
        StubHttpMessageHandler handler,
        NewsOptions options,
        TestClock clock)
    {
        var store = new EfNewsStore(new TestDbContextFactory(_databaseName));
        var source = CreateSource(handler, options, clock);
        return new NewsSyncService(
            new FixedProvider(items),
            store,
            NullLogger<NewsSyncService>.Instance,
            source,
            Options.Create(options));
    }

    private static CointelegraphRssCoverSource CreateSource(
        StubHttpMessageHandler handler,
        NewsOptions options,
        TestClock clock)
        => new(
            new StubHttpClientFactory(new HttpClient(handler)),
            new TestOptionsMonitor(options),
            new TestHostEnvironment("Development"),
            clock,
            NullLogger<CointelegraphRssCoverSource>.Instance);

    private AppDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new AppDbContext(options);
    }

    private static NewsOptions DefaultOptions() => new()
    {
        Rss = new NewsRssOptions
        {
            Enabled = true,
            CointelegraphUrl = "https://cointelegraph.com/rss"
        },
        Images = new NewsImagesOptions
        {
            GenericPatterns = ["static2.finnhub.io/file/publicdatany/hmpimage/"],
            AllowedImageHosts = ["s3-images.ctmedia.io"]
        }
    };

    private static ExternalNewsItem Item(string title, string? image, string url = "https://cointelegraph.com/news/story")
        => new(
            "Cointelegraph",
            "cointelegraph",
            null,
            title,
            null,
            null,
            url,
            image,
            DateTimeOffset.UtcNow,
            "crypto",
            ["BTC"]);

    private static string Feed(params (string Title, string? CoverUrl)[] items)
    {
        var builder = new StringBuilder(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><rss version=\"2.0\" xmlns:media=\"http://search.yahoo.com/mrss/\"><channel><title>Cointelegraph</title>");
        foreach (var (title, coverUrl) in items)
        {
            builder.Append("<item><title>").Append(SecurityElement.Escape(title)).Append("</title>");
            builder.Append("<link>https://cointelegraph.com/news/story</link>");
            if (coverUrl is not null)
            {
                builder.Append("<media:content url=\"").Append(SecurityElement.Escape(coverUrl))
                    .Append("\" type=\"image/jpeg\" />");
            }

            builder.Append("</item>");
        }

        builder.Append("</channel></rss>");
        return builder.ToString();
    }

    private sealed class FixedProvider(IReadOnlyList<ExternalNewsItem> items) : INewsProvider
    {
        public Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
            => Task.FromResult(items);
    }

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class TestOptionsMonitor(NewsOptions value) : IOptionsMonitor<NewsOptions>
    {
        public NewsOptions CurrentValue => value;
        public NewsOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<NewsOptions, string?> listener) => null;
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "MyBackend.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(responder(request));
        }

        public static HttpResponseMessage Xml(string xml) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(xml, Encoding.UTF8, "application/rss+xml")
        };

        public static HttpResponseMessage Status(HttpStatusCode statusCode) => new(statusCode);
    }
}
