using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Infrastructure;

internal sealed class InMemoryNewsProvider : INewsProvider
{
    private readonly TimeProvider _clock;

    public InMemoryNewsProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var items = new List<ExternalNewsItem>();

        void Add(string src, string handle, int minsAgo, string cat, string en, string? es, string summary, string url, string? img, params string[] tickers)
        {
            items.Add(new ExternalNewsItem(src, handle, null, en, es, summary, url, img, now.AddMinutes(-minsAgo), cat, tickers));
        }

        for (int i = 0; i < 15; i++)
        {
            Add("Investing", "investing", 5 + i * 7, "forex",
                $"EUR/USD holds range as traders weigh rate path #{i + 1}",
                i % 2 == 0 ? $"EUR/USD se mantiene en rango mientras el mercado evalúa tasas #{i + 1}" : null,
                "Traders reassess rate expectations as major FX pairs stay within recent ranges.",
                $"https://example.com/investing/forex-{i + 1}", i % 3 == 0 ? "https://images.example.com/news/fx.jpg" : null,
                "EURUSD", "USDJPY");
        }
        for (int i = 0; i < 15; i++)
        {
            Add("Reuters", "reuters", 10 + i * 9, "markets",
                $"Global stocks {(i % 2 == 0 ? "edge higher" : "slip")} on earnings outlook #{i + 1}",
                i % 3 == 0 ? $"Las bolsas globales {(i % 2 == 0 ? "suben" : "caen")} por resultados #{i + 1}" : null,
                "Equities move as investors digest earnings and macro signals.",
                $"https://example.com/reuters/markets-{i + 1}", i % 4 == 0 ? "https://images.example.com/news/markets.jpg" : null,
                "SPX");
        }
        for (int i = 0; i < 15; i++)
        {
            Add("CoinDesk", "coindesk", 3 + i * 6, "crypto",
                $"Bitcoin {(i % 2 == 0 ? "tests resistance" : "finds support")} as volume builds #{i + 1}",
                i % 2 == 1 ? $"Bitcoin {(i % 2 == 0 ? "prueba resistencia" : "encuentra soporte")} con más volumen #{i + 1}" : null,
                "Bitcoin price action draws attention as traders watch key levels and volume.",
                $"https://example.com/coindesk/btc-{i + 1}", i % 2 == 0 ? "https://images.example.com/news/btc.jpg" : null,
                "BTC");
        }
        for (int i = 0; i < 15; i++)
        {
            Add("Cointelegraph", "cointelegraph", 8 + i * 8, "crypto",
                $"Altcoins rotate as ETH momentum {(i % 2 == 0 ? "strengthens" : "cools")} #{i + 1} with a longer headline to exercise truncation and wrapping in the feed card layout",
                i % 4 == 0 ? $"Las altcoins rotan mientras el impulso de ETH {(i % 2 == 0 ? "aumenta" : "se enfría")} #{i + 1}" : null,
                "ETH momentum shifts as capital rotates across major altcoins.",
                $"https://example.com/cointelegraph/alt-{i + 1}", null,
                "BTC", "ETH");
        }

        return Task.FromResult<IReadOnlyList<ExternalNewsItem>>(items);
    }
}
