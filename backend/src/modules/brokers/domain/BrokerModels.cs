namespace MyBackend.Modules.Brokers.Domain;

public sealed record BrokerConnectionModel(
    Guid Id,
    string UserId,
    string Platform,
    string Broker,
    string Server,
    string ExternalAccountId,
    string AccountMode,
    bool HasCredentialKey,
    string Status,
    DateTime? LastSyncAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CreateBrokerConnectionCommand(
    string Platform,
    string Broker,
    string Server,
    string ExternalAccountId,
    string AccountMode,
    string? KeyHash);

public enum BrokerConnectionMutationStatus
{
    Ok,
    Duplicate,
    NotFound,
    HasLinkedTrades
}

public sealed record BrokerConnectionMutationResult(
    BrokerConnectionMutationStatus Status,
    BrokerConnectionModel? Connection = null);

public interface IBrokerConnectionStore
{
    Task<IReadOnlyList<BrokerConnectionModel>> ListAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<BrokerConnectionModel?> GetAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken);

    Task<BrokerConnectionMutationResult> CreateAsync(
        string userId,
        CreateBrokerConnectionCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<BrokerConnectionMutationResult> RotateKeyAsync(
        string userId,
        Guid id,
        string keyHash,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<BrokerConnectionModel?> DisconnectAsync(
        string userId,
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<BrokerConnectionMutationStatus> DeleteAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken);
}
