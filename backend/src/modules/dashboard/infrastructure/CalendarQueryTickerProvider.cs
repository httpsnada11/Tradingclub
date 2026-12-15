using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Adapter that feeds the dashboard ticker from the calendar module's public
/// <see cref="ICalendarQuery"/> contract. This is the only dashboard type that
/// references the calendar module, and it uses only the public contract (never
/// calendar application, domain or infrastructure internals).
/// </summary>
internal sealed class CalendarQueryTickerProvider : ICalendarTickerProvider
{
    private readonly ICalendarQuery _calendar;

    public CalendarQueryTickerProvider(ICalendarQuery calendar)
    {
        _calendar = calendar;
    }

    public async Task<IReadOnlyList<EconomicCalendarItem>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var events = await _calendar.GetUpcomingAsync(take, cancellationToken);

        return events
            .Select(item => new EconomicCalendarItem(
                item.Id,
                item.Currency,
                item.TitleEn,
                item.Forecast,
                item.StartsAtUtc))
            .ToList();
    }
}
