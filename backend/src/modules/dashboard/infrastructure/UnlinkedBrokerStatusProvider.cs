using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

/// <summary>
/// Honest broker status provider until live MT4/MT5 user broker linking is persisted.
/// Never returns fabricated broker names or fake verification states.
/// </summary>
public sealed class UnlinkedBrokerStatusProvider : IBrokerStatusProvider
{
    public Task<BrokerStatus> GetStatusAsync(string userId, CancellationToken cancellationToken)
    {
        var status = new BrokerStatus(
            BrokerVerificationStatus.Unverified,
            null,
            "No broker account connected yet.");

        return Task.FromResult(status);
    }
}
