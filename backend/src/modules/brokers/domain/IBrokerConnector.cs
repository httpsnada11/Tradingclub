namespace MyBackend.Modules.Brokers.Domain;

public sealed record BrokerAccountRef(
    string Platform,
    string Server,
    string ExternalAccountId);

public sealed record BrokerTradeSnapshot(
    string ExternalTradeId,
    string Symbol,
    string Direction,
    decimal Volume,
    decimal? OpenPrice,
    decimal? ClosePrice,
    DateTime OpenedAtUtc,
    DateTime? ClosedAtUtc,
    decimal? RealizedPnl,
    decimal? Commission,
    decimal? Swap,
    string? Currency);

public sealed record BrokerVerificationResult(
    bool Connected,
    string Message,
    DateTime CheckedAtUtc);

public sealed class BrokerConnectorOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);
    public int MaxRetries { get; init; } = 2;
    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromMilliseconds(200);
    public int CircuitFailureThreshold { get; init; } = 3;
    public TimeSpan CircuitBreakDuration { get; init; } = TimeSpan.FromSeconds(30);
}

public sealed class BrokerConnectorException(string message, bool isTransient = true, Exception? innerException = null)
    : Exception(message, innerException)
{
    public bool IsTransient { get; } = isTransient;
}

/// <summary>
/// Platform-independent, read-only broker connector contract (no server-mutating operations).
/// </summary>
public interface IBrokerConnector
{
    Task<BrokerVerificationResult> VerifyConnectionAsync(
        BrokerAccountRef account,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<BrokerTradeSnapshot>> FetchTradesAsync(
        BrokerAccountRef account,
        DateTime? sinceUtc,
        CancellationToken cancellationToken);
}
