using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

public sealed class InMemoryFeedProvider : IFeedProvider
{
    private static readonly (FeedItemType Type, string Title, string Subtitle, int MinutesFromNow)[] Items =
    {
        (FeedItemType.Calendar, "US Core CPI release", "High-volatility window for USD pairs", 60),
        (FeedItemType.Notification, "New journal template", "The London-session template is now available", -5),
        (FeedItemType.Calendar, "ECB policy decision", "Rate decision followed by a press conference", 240),
        (FeedItemType.Notification, "Broker maintenance", "XM Markets will pause withdrawals for 30 minutes", -90),
        (FeedItemType.Calendar, "Non-farm payrolls", "Monthly US labour-market report", 1440),
        (FeedItemType.Notification, "Signal published", "EUR/USD long idea shared with your group", -180),
        (FeedItemType.Calendar, "Bank of Japan statement", "Watch for guidance on the yield curve", 1560),
        (FeedItemType.Notification, "Weekly recap ready", "Your performance summary is available", -2880),
        (FeedItemType.Calendar, "UK GDP release", "Quarterly growth estimate", 2880),
        (FeedItemType.Notification, "New course module", "Risk sizing fundamentals unlocked", -4320),
        (FeedItemType.Calendar, "FOMC minutes", "Insight into the latest policy debate", 4320),
        (FeedItemType.Notification, "Payout processed", "Your copy-trading profit share was credited", -5760),
        (FeedItemType.Calendar, "Canada employment change", "Labour-market health check", 5760),
        (FeedItemType.Notification, "Community highlight", "Top trade breakdown posted in the forum", -7200),
    };

    private readonly TimeProvider _clock;

    public InMemoryFeedProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<FeedPage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 50);

        var all = Items
            .Select((item, index) => new FeedItem(
                $"feed-{index + 1}",
                item.Type,
                item.Title,
                item.Subtitle,
                now.AddMinutes(item.MinutesFromNow)))
            .ToList();

        var pageItems = all
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToList();

        return Task.FromResult(new FeedPage(pageItems, safePage, safeSize, all.Count));
    }
}
