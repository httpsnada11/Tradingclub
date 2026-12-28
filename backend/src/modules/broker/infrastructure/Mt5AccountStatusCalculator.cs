using MyBackend.Modules.Broker.Domain;

namespace MyBackend.Modules.Broker.Infrastructure;

public static class Mt5AccountStatusCalculator
{
    public const int RunningMaxSeconds = 30;
    public const int StaleMaxSeconds = 120;

    public static Mt5ConnectionStatus Compute(DateTime? lastHeartbeatAtUtc, DateTime utcNow)
    {
        if (lastHeartbeatAtUtc is null)
        {
            return Mt5ConnectionStatus.Offline;
        }

        var ageSeconds = (utcNow - DateTime.SpecifyKind(lastHeartbeatAtUtc.Value, DateTimeKind.Utc)).TotalSeconds;
        if (ageSeconds <= RunningMaxSeconds)
        {
            return Mt5ConnectionStatus.Running;
        }
        if (ageSeconds <= StaleMaxSeconds)
        {
            return Mt5ConnectionStatus.Stale;
        }
        return Mt5ConnectionStatus.Offline;
    }

    public static string ToWire(Mt5ConnectionStatus status) => status switch
    {
        Mt5ConnectionStatus.Running => "Running",
        Mt5ConnectionStatus.Stale => "Stale",
        _ => "Offline",
    };
}
