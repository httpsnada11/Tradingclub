using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Domain.Ports;

namespace MyBackend.Modules.Calendar.Infrastructure;

/// <summary>
/// Optional caching decorator. The mock feed is generated relative to the UTC
/// day, so caching per day keeps responses stable without going stale across
/// midnight. A real feed adapter can keep the same decorator.
/// </summary>
internal sealed class CachingEconomicEventProvider : IEconomicEventProvider
{
    private readonly IEconomicEventProvider _inner;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private DateOnly? _cachedDay;
    private IReadOnlyList<EconomicEvent>? _cached;

    public CachingEconomicEventProvider(IEconomicEventProvider inner, TimeProvider clock)
    {
        _inner = inner;
        _clock = clock;
    }

    public async Task<IReadOnlyList<EconomicEvent>> GetEventsAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);

        if (_cached is not null && _cachedDay == today)
        {
            return _cached;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_cached is not null && _cachedDay == today)
            {
                return _cached;
            }

            _cached = await _inner.GetEventsAsync(cancellationToken);
            _cachedDay = today;
            return _cached;
        }
        finally
        {
            _gate.Release();
        }
    }
}
