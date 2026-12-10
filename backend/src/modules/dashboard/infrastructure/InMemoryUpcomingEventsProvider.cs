using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

public sealed class InMemoryUpcomingEventsProvider : IUpcomingEventsProvider
{
    private static readonly (int DaysFromNow, string Time, string[] Tags, string Title, EventMode Mode, string Action)[] Items =
    {
        (1, "18:00", new[] { "Featured" }, "Live market outlook: Q1 positioning", EventMode.Online, "Register"),
        (2, "16:30", new[] { "Every Friday" }, "Weekly wrap-up with the trading desk", EventMode.YouTube, "Join"),
        (4, "19:00", new[] { "Featured", "Workshop" }, "Risk management for volatile sessions", EventMode.Online, "Register"),
        (7, "15:00", new[] { "Community" }, "Open mic: trade reviews and Q&A", EventMode.YouTube, "Join"),
        (9, "17:30", new[] { "Featured" }, "Building a repeatable journal routine", EventMode.Online, "Register"),
    };

    private readonly TimeProvider _clock;

    public InMemoryUpcomingEventsProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<IReadOnlyList<UpcomingEvent>> GetUpcomingAsync(int take, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        var events = Items
            .Take(Math.Max(0, take))
            .Select((item, index) => new UpcomingEvent(
                $"event-{index + 1}",
                today.AddDays(item.DaysFromNow),
                item.Tags,
                item.Title,
                TimeOnly.Parse(item.Time),
                item.Mode,
                item.Action,
                $"/events/{index + 1}"))
            .ToList();

        return Task.FromResult<IReadOnlyList<UpcomingEvent>>(events);
    }
}
