using MyBackend.Modules.Broker.Contracts;
using MyBackend.Modules.Dashboard.Domain;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Broker.Infrastructure;

/// <summary>
/// Real Dashboard broker status adapter backed by BrokerModule's public IBrokerAccountQuery contract.
/// </summary>
public sealed class LiveBrokerStatusProvider : IBrokerStatusProvider
{
    private readonly IBrokerAccountQuery _brokerQuery;

    public LiveBrokerStatusProvider(IBrokerAccountQuery brokerQuery)
    {
        _brokerQuery = brokerQuery;
    }

    public async Task<BrokerStatus> GetStatusAsync(string userId, CancellationToken cancellationToken)
    {
        var active = await _brokerQuery.GetActiveForUserAsync(userId, cancellationToken);
        if (active is null)
        {
            return new BrokerStatus(
                BrokerVerificationStatus.Unverified,
                null,
                "No MT5 account connected yet.");
        }

        if (active.ConnectionStatus == "Running")
        {
            var loginLabel = active.AccountLogin.HasValue ? $"#{active.AccountLogin.Value}" : "Pending login";
            var serverLabel = string.IsNullOrWhiteSpace(active.BrokerServer) ? "" : $" on {active.BrokerServer}";
            return new BrokerStatus(
                BrokerVerificationStatus.Verified,
                $"{active.AccountType} {loginLabel}",
                $"Connected{serverLabel} · Balance {active.Balance:N2} {active.Currency}");
        }

        return new BrokerStatus(
            BrokerVerificationStatus.Pending,
            active.AccountLogin.HasValue ? $"#{active.AccountLogin.Value}" : "MT5",
            active.ConnectionStatus == "Stale"
                ? "MT5 connection is stale. Check that TradingClubBridge EA is running."
                : "MT5 terminal is offline. Start MT5 with Algo Trading enabled.");
    }
}
