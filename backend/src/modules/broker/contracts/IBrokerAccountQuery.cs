namespace MyBackend.Modules.Broker.Contracts;

public sealed record ActiveBrokerSummary(
    Guid AccountId,
    long? AccountLogin,
    string? BrokerServer,
    string AccountType,
    string ConnectionStatus,
    bool TradeAllowed,
    decimal Balance,
    decimal Equity,
    string Currency,
    DateTime? LastHeartbeatAtUtc);

/// <summary>
/// Public read contract exposed by BrokerModule for cross-module consumers
/// (e.g., Dashboard broker banner). Never leaks EF entities or secrets.
/// </summary>
public interface IBrokerAccountQuery
{
    Task<ActiveBrokerSummary?> GetActiveForUserAsync(
        string userId,
        CancellationToken cancellationToken);
}
