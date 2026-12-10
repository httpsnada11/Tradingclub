using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Dashboard.Infrastructure;

public sealed class InMemoryBrokerStatusProvider : IBrokerStatusProvider
{
    public Task<BrokerStatus> GetStatusAsync(string userId, CancellationToken cancellationToken)
    {
        var status = new BrokerStatus(
            BrokerVerificationStatus.Pending,
            "XM Markets",
            "Your broker account is pending verification. Open your account to finish onboarding.");

        return Task.FromResult(status);
    }
}
