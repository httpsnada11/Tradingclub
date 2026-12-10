using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

public sealed class InMemoryEconomicCalendarProvider : IEconomicCalendarProvider
{
    private static readonly (string Currency, string Event, string? Forecast, int MinutesFromNow)[] Items =
    {
        ("USD", "Core CPI (MoM)", "0.3%", 25),
        ("EUR", "ECB Deposit Rate", "3.25%", 70),
        ("GBP", "GDP Growth (QoQ)", "0.2%", 130),
        ("USD", "Initial Jobless Claims", "221K", 190),
        ("JPY", "BoJ Policy Statement", null, 260),
        ("AUD", "Retail Sales (MoM)", "0.4%", 320),
    };

    private readonly TimeProvider _clock;

    public InMemoryEconomicCalendarProvider(TimeProvider clock)
    {
        _clock = clock;
    }

    public Task<IReadOnlyList<EconomicCalendarItem>> GetUpcomingAsync(int take, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var items = Items
            .Take(Math.Max(0, take))
            .Select((item, index) => new EconomicCalendarItem(
                $"econ-{index + 1}",
                item.Currency,
                item.Event,
                item.Forecast,
                now.AddMinutes(item.MinutesFromNow)))
            .ToList();

        return Task.FromResult<IReadOnlyList<EconomicCalendarItem>>(items);
    }
}
