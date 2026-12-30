using MyBackend.Modules.Brokers.Domain;

namespace MyBackend.Modules.Brokers.Infrastructure;

/// <summary>
/// Deterministic read-only mock broker connector for local development and tests.
/// </summary>
public sealed class MockBrokerConnector(TimeProvider clock) : IBrokerConnector
{
    public Task<BrokerVerificationResult> VerifyConnectionAsync(
        BrokerAccountRef account,
        CancellationToken cancellationToken) =>
        Task.FromResult(new BrokerVerificationResult(
            Connected: true,
            Message: $"Mock connection verified for {account.Platform}:{account.Server}/{account.ExternalAccountId}.",
            CheckedAtUtc: clock.GetUtcNow().UtcDateTime));

    public Task<IReadOnlyList<BrokerTradeSnapshot>> FetchTradesAsync(
        BrokerAccountRef account,
        DateTime? sinceUtc,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<BrokerTradeSnapshot> empty = [];
        return Task.FromResult(empty);
    }
}
