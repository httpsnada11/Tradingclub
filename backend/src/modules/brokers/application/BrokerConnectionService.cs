using System.Security.Cryptography;
using System.Text;
using MyBackend.Modules.Brokers.Api.Customer;
using MyBackend.Modules.Brokers.Domain;

namespace MyBackend.Modules.Brokers.Application;

public enum BrokerServiceStatus
{
    Ok,
    ValidationFailed,
    NotFound,
    Conflict
}

public sealed record BrokerServiceResult<T>(
    BrokerServiceStatus Status,
    T? Value = default,
    IDictionary<string, string[]>? Errors = null,
    string? Message = null);

public interface IBrokerConnectionService
{
    Task<IReadOnlyList<BrokerConnectionDto>> ListAsync(string userId, CancellationToken cancellationToken);
    Task<BrokerConnectionDto?> GetAsync(string userId, Guid id, CancellationToken cancellationToken);
    Task<BrokerServiceResult<BrokerConnectionDto>> CreateAsync(string userId, CreateBrokerConnectionRequest request, CancellationToken cancellationToken);
    Task<BrokerServiceResult<BrokerConnectionDto>> RotateKeyAsync(string userId, Guid id, RotateBrokerKeyRequest request, CancellationToken cancellationToken);
    Task<BrokerServiceResult<BrokerConnectionDto>> DisconnectAsync(string userId, Guid id, CancellationToken cancellationToken);
    Task<BrokerServiceResult<bool>> DeleteAsync(string userId, Guid id, CancellationToken cancellationToken);
}

public sealed class BrokerConnectionService(IBrokerConnectionStore store, TimeProvider clock) : IBrokerConnectionService
{
    private static readonly HashSet<string> AllowedModes = new(StringComparer.OrdinalIgnoreCase) { "live", "demo" };

    public async Task<IReadOnlyList<BrokerConnectionDto>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        var items = await store.ListAsync(userId, cancellationToken);
        return items.Select(ToDto).ToList();
    }

    public async Task<BrokerConnectionDto?> GetAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        var item = await store.GetAsync(userId, id, cancellationToken);
        return item is null ? null : ToDto(item);
    }

    public async Task<BrokerServiceResult<BrokerConnectionDto>> CreateAsync(
        string userId,
        CreateBrokerConnectionRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        var platform = (request.Platform ?? string.Empty).Trim().ToLowerInvariant();
        if (platform.Length == 0 || platform.Length > 32)
        {
            errors["platform"] = ["platform is required and must be at most 32 characters."];
        }

        var broker = (request.Broker ?? string.Empty).Trim();
        if (broker.Length == 0 || broker.Length > 120)
        {
            errors["broker"] = ["broker is required and must be at most 120 characters."];
        }

        var server = (request.Server ?? string.Empty).Trim();
        if (server.Length == 0 || server.Length > 120)
        {
            errors["server"] = ["server is required and must be at most 120 characters."];
        }

        var externalAccountId = (request.ExternalAccountId ?? string.Empty).Trim();
        if (externalAccountId.Length == 0 || externalAccountId.Length > 64)
        {
            errors["externalAccountId"] = ["externalAccountId is required and must be at most 64 characters."];
        }

        var accountMode = (request.AccountMode ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedModes.Contains(accountMode))
        {
            errors["accountMode"] = ["accountMode must be 'live' or 'demo'."];
        }

        string? keyHash = null;
        if (!string.IsNullOrWhiteSpace(request.CredentialKey))
        {
            var rawKey = request.CredentialKey.Trim();
            if (rawKey.Length < 12)
            {
                errors["credentialKey"] = ["credentialKey must be at least 12 characters."];
            }
            else
            {
                keyHash = HashKey(rawKey);
            }
        }

        if (errors.Count > 0)
        {
            return new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var res = await store.CreateAsync(
            userId,
            new CreateBrokerConnectionCommand(platform, broker, server, externalAccountId, accountMode, keyHash),
            nowUtc,
            cancellationToken);

        return res.Status switch
        {
            BrokerConnectionMutationStatus.Ok => new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.Ok, Value: ToDto(res.Connection!)),
            BrokerConnectionMutationStatus.Duplicate => new BrokerServiceResult<BrokerConnectionDto>(
                BrokerServiceStatus.Conflict,
                Message: "This broker account or credential key is already linked."),
            _ => new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.NotFound)
        };
    }

    public async Task<BrokerServiceResult<BrokerConnectionDto>> RotateKeyAsync(
        string userId,
        Guid id,
        RotateBrokerKeyRequest request,
        CancellationToken cancellationToken)
    {
        var rawKey = (request.CredentialKey ?? string.Empty).Trim();
        if (rawKey.Length < 12)
        {
            return new BrokerServiceResult<BrokerConnectionDto>(
                BrokerServiceStatus.ValidationFailed,
                Errors: new Dictionary<string, string[]>
                {
                    ["credentialKey"] = ["credentialKey must be at least 12 characters."]
                });
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var res = await store.RotateKeyAsync(userId, id, HashKey(rawKey), nowUtc, cancellationToken);
        return res.Status switch
        {
            BrokerConnectionMutationStatus.Ok => new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.Ok, Value: ToDto(res.Connection!)),
            BrokerConnectionMutationStatus.Duplicate => new BrokerServiceResult<BrokerConnectionDto>(
                BrokerServiceStatus.Conflict,
                Message: "This credential key is already in use."),
            _ => new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.NotFound)
        };
    }

    public async Task<BrokerServiceResult<BrokerConnectionDto>> DisconnectAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var updated = await store.DisconnectAsync(userId, id, nowUtc, cancellationToken);
        return updated is null
            ? new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.NotFound)
            : new BrokerServiceResult<BrokerConnectionDto>(BrokerServiceStatus.Ok, Value: ToDto(updated));
    }

    public async Task<BrokerServiceResult<bool>> DeleteAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var status = await store.DeleteAsync(userId, id, cancellationToken);
        return status switch
        {
            BrokerConnectionMutationStatus.Ok => new BrokerServiceResult<bool>(BrokerServiceStatus.Ok, Value: true),
            BrokerConnectionMutationStatus.HasLinkedTrades => new BrokerServiceResult<bool>(
                BrokerServiceStatus.Conflict,
                Message: "Cannot delete a broker account with existing trades. Disconnect it instead."),
            _ => new BrokerServiceResult<bool>(BrokerServiceStatus.NotFound)
        };
    }

    private static string HashKey(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexStringLower(bytes);
    }

    private static BrokerConnectionDto ToDto(BrokerConnectionModel m) => new(
        m.Id,
        m.Platform,
        m.Broker,
        m.Server,
        m.ExternalAccountId,
        m.AccountMode,
        m.HasCredentialKey,
        m.Status,
        m.LastSyncAtUtc,
        m.CreatedAtUtc,
        m.UpdatedAtUtc);
}
