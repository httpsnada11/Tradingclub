using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News;
using MyBackend.Modules.News.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class FinnhubNewsProviderTests
{
    [Fact]
    public async Task Maps_finnhub_item_and_converts_unix_seconds_to_utc()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(HttpStatusCode.OK,
            """
            [
              {
                "category": "general",
                "datetime": 1718978400,
                "headline": "Market <b>moves</b>",
                "id": 101,
                "image": "https://images.example.com/a.jpg",
                "related": "AAPL, msft, aapl",
                "source": "Yahoo Finance",
                "summary": "<p>Stocks moved <strong>higher</strong>.</p>",
                "url": "https://example.com/story?utm_source=x&id=1#frag"
              }
            ]
            """));
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["general"] }
        });

        var items = await provider.FetchRecentAsync(CancellationToken.None);

        var item = Assert.Single(items);
        Assert.Equal("Market <b>moves</b>", item.TitleEn);
        Assert.Equal("Stocks moved higher.", item.Summary);
        Assert.Equal("markets", item.Category);
        Assert.Equal(new DateTimeOffset(2024, 6, 21, 14, 0, 0, TimeSpan.Zero), item.PublishedAtUtc);
        Assert.Equal("https://example.com/story?id=1", item.Url);
        Assert.Equal("yahoo-finance", item.SourceHandle);
        Assert.Equal(new[] { "AAPL", "MSFT" }, item.Tickers);
        Assert.Equal("101", item.ExternalId);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("secret", request.Headers.GetValues("X-Finnhub-Token").Single());
        Assert.DoesNotContain("token=", request.RequestUri!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sends_minId_after_first_successful_category_fetch()
    {
        var payload = """
            [
              {"category":"crypto","datetime":1718978400,"headline":"One","id":55,"image":"https://img.example.com/1.png","related":"BTC","source":"CoinDesk","summary":"S1","url":"https://example.com/1"},
              {"category":"crypto","datetime":1718978500,"headline":"Two","id":59,"image":"https://img.example.com/2.png","related":"ETH","source":"CoinDesk","summary":"S2","url":"https://example.com/2"}
            ]
            """;
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(HttpStatusCode.OK, payload));
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["crypto"] }
        });

        await provider.FetchRecentAsync(CancellationToken.None);
        await provider.FetchRecentAsync(CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("category=crypto", handler.Requests[0].RequestUri!.Query);
        Assert.DoesNotContain("minId=", handler.Requests[0].RequestUri!.Query);
        Assert.Contains("minId=59", handler.Requests[1].RequestUri!.Query);
    }

    [Fact]
    public async Task Empty_api_key_returns_empty_and_does_not_call_http()
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("HTTP should not be called"));
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "   ", Categories = ["general"] }
        });

        var items = await provider.FetchRecentAsync(CancellationToken.None);

        Assert.Empty(items);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Empty_api_key_logs_one_clear_warning_across_fetches()
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("HTTP should not be called"));
        var logger = new CapturingLogger<FinnhubNewsProvider>();
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "", Categories = ["general"] }
        }, logger: logger);

        Assert.Empty(await provider.FetchRecentAsync(CancellationToken.None));
        Assert.Empty(await provider.FetchRecentAsync(CancellationToken.None));

        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("News:Finnhub:ApiKey", warning.Message);
    }

    [Fact]
    public async Task Unauthorized_returns_empty_without_throwing()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["general"] }
        });

        var items = await provider.FetchRecentAsync(CancellationToken.None);

        Assert.Empty(items);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Rate_limit_backs_off_and_honors_retry_after()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var clock = new TestClock { UtcNow = now };
        var calls = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            calls++;
            if (calls == 1)
            {
                var response = new HttpResponseMessage((HttpStatusCode)429);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
                return response;
            }

            return StubHttpMessageHandler.Json(HttpStatusCode.OK, "[]");
        });
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["general"] }
        }, clock);

        var first = await provider.FetchRecentAsync(CancellationToken.None);
        clock.UtcNow = now.AddSeconds(10);
        var second = await provider.FetchRecentAsync(CancellationToken.None);
        clock.UtcNow = now.AddSeconds(31);
        var third = await provider.FetchRecentAsync(CancellationToken.None);

        Assert.Empty(first);
        Assert.Empty(second);
        Assert.Empty(third);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task One_category_failure_does_not_stop_other_categories()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var category = request.RequestUri!.Query.Contains("category=forex", StringComparison.Ordinal) ? "forex" : "crypto";
            if (category == "forex") throw new HttpRequestException("boom");
            return StubHttpMessageHandler.Json(HttpStatusCode.OK,
                """
                [{"category":"crypto","datetime":1718978400,"headline":"BTC","id":7,"image":"https://img.example.com/1.png","related":"BTC","source":"CoinDesk","summary":"ok","url":"https://example.com/ok"}]
                """);
        });
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["forex", "crypto"] }
        });

        var items = await provider.FetchRecentAsync(CancellationToken.None);

        var item = Assert.Single(items);
        Assert.Equal("crypto", item.Category);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Response_size_cap_rejects_oversized_payload_without_throwing_from_worker()
    {
        var handler = new StubHttpMessageHandler(_ => StubHttpMessageHandler.Json(HttpStatusCode.OK,
            "[" + new string('x', 100 * 1024) + "]"));
        var provider = CreateProvider(handler, new NewsOptions
        {
            Provider = "Finnhub",
            Finnhub = new FinnhubNewsOptions { ApiKey = "secret", Categories = ["general"], MaxResponseBytes = 64 * 1024 }
        });

        var items = await provider.FetchRecentAsync(CancellationToken.None);

        Assert.Empty(items);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public void Cleans_html_and_truncates_summary_to_280_chars()
    {
        var summary = "<p>" + new string('a', 300) + "</p>";

        var cleaned = FinnhubNewsProvider.CleanSummary(summary);

        Assert.NotNull(cleaned);
        Assert.Equal(280, cleaned!.Length);
        Assert.DoesNotContain("<", cleaned);
    }

    [Fact]
    public void Parses_and_dedupes_tickers()
    {
        var tickers = FinnhubNewsProvider.ParseTickers(" aapl,MSFT,aapl, btc,eth,sol,xrp,ada,doge,ltc,link,extra ");

        Assert.Equal(10, tickers.Count);
        Assert.Equal(new[] { "AAPL", "MSFT", "BTC", "ETH", "SOL", "XRP", "ADA", "DOGE", "LTC", "LINK" }, tickers);
    }

    private static FinnhubNewsProvider CreateProvider(
        StubHttpMessageHandler handler,
        NewsOptions options,
        TestClock? clock = null,
        ILogger<FinnhubNewsProvider>? logger = null)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://finnhub.io/api/v1/") };
        var factory = new StubHttpClientFactory(client);
        var monitor = new TestOptionsMonitor(options);
        return new FinnhubNewsProvider(factory, monitor, logger ?? NullLogger<FinnhubNewsProvider>.Instance, clock ?? new TestClock());
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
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

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(responder(request));
        }

        public static HttpResponseMessage Json(HttpStatusCode statusCode, string json)
            => new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
