using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

public sealed class InMemoryNewsProvider : INewsProvider
{
    private static readonly (string Source, string Title, string? Url)[] Headlines =
    {
        ("Reuters", "Dollar steadies as traders weigh the next central-bank move", null),
        ("Bloomberg", "Gold holds near weekly high on safe-haven demand", null),
        ("CNBC", "Oil slips as supply concerns ease", null),
        ("ForexLive", "ECB policymakers signal patience on further cuts", null),
        ("MarketWatch", "US futures point to a firmer open on tech strength", null),
        ("Reuters", "Yen firms after upbeat wage data", null),
        ("Bloomberg", "Copper rallies on infrastructure spending hopes", null),
        ("Investing.com", "Bitcoin trades sideways ahead of key data", null),
    };

    private readonly TimeProvider _clock;

    public InMemoryNewsProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<IReadOnlyList<NewsHeadline>> GetHeadlinesAsync(int take, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var items = Headlines
            .Take(Math.Max(0, take))
            .Select((headline, index) => new NewsHeadline(
                $"news-{index + 1}",
                headline.Title,
                headline.Source,
                now.AddMinutes(-(index + 1) * 7),
                headline.Url))
            .ToList();

        return Task.FromResult<IReadOnlyList<NewsHeadline>>(items);
    }
}
