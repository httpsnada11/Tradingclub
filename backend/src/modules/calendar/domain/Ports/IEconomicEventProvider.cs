using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Domain.Ports;

/// <summary>
/// Source of raw economic events. Real feeds are plugged in here (inside
/// infrastructure); application and API code only see this port.
/// </summary>
public interface IEconomicEventProvider
{
    Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken);
}
