using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Domain.Ports;

/// <summary>
/// Source of raw economic events. Real feeds are plugged in here (inside
/// infrastructure); application and API code only see this port.
/// </summary>
public interface IEconomicEventProvider
{
    Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken);

    async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        EconomicImpact? impact,
        string? currency,
        CancellationToken cancellationToken)
    {
        var events = await GetEventsAsync(cancellationToken);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();

        return events
            .Where(item => item.StartsAtUtc >= fromUtc && item.StartsAtUtc <= toUtc)
            .Where(item => impact is null || item.Impact == impact)
            .Where(item => normalizedCurrency is null
                || string.Equals(item.Currency, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.StartsAtUtc)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
    }
}
