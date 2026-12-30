namespace MyBackend.Modules.Brokers.Api.Customer;

public sealed record CreateBrokerConnectionRequest(
    string Platform,
    string Broker,
    string Server,
    string ExternalAccountId,
    string AccountMode,
    string? CredentialKey = null);

public sealed record RotateBrokerKeyRequest(string CredentialKey);

/// <summary>
/// Public broker connection DTO. Never includes raw credentials, passwords, or key hashes.
/// </summary>
public sealed record BrokerConnectionDto(
    Guid Id,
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
