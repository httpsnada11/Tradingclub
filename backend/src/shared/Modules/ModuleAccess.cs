namespace MyBackend.Shared.Modules;

public static class ModuleAccessState
{
    public const string Available = "available";
    public const string Locked = "locked";
}

public static class ModuleLockReason
{
    public const string UpgradeRequired = "upgrade-required";
    public const string PermissionRequired = "permission-required";
}

public sealed record ModuleCatalogItem(
    string Id,
    string Route,
    string NameKey,
    string DescriptionKey,
    string Icon,
    string Layout,
    int Order,
    string? Entitlement,
    IReadOnlyList<string>? Permissions,
    string State,
    string? Reason);

public interface IEntitlementProvider
{
    Task<bool> HasEntitlementAsync(
        string userId,
        string entitlement,
        CancellationToken cancellationToken);
}

/// <summary>
/// Demo entitlement source. The customer account has every entitlement except
/// Telegram access, so /api/modules can prove locked and available states.
/// </summary>
public sealed class InMemoryEntitlementProvider : IEntitlementProvider
{
    private readonly IReadOnlySet<string> _lockedEntitlements;

    public InMemoryEntitlementProvider()
        : this(new[] { "telegram-access" })
    {
    }

    public InMemoryEntitlementProvider(IEnumerable<string> lockedEntitlements)
    {
        _lockedEntitlements = lockedEntitlements.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public Task<bool> HasEntitlementAsync(
        string userId,
        string entitlement,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(!_lockedEntitlements.Contains(entitlement));
    }
}

public interface IPermissionProvider
{
    Task<bool> HasPermissionAsync(
        string userId,
        string permission,
        CancellationToken cancellationToken);
}

/// <summary>
/// Demo permission source. Module permissions are still checked server-side;
/// the in-memory adapter simply grants them until real roles and permissions land.
/// </summary>
public sealed class InMemoryPermissionProvider : IPermissionProvider
{
    private readonly IReadOnlySet<string> _deniedPermissions;

    public InMemoryPermissionProvider()
        : this(Array.Empty<string>())
    {
    }

    public InMemoryPermissionProvider(IEnumerable<string> deniedPermissions)
    {
        _deniedPermissions = deniedPermissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public Task<bool> HasPermissionAsync(
        string userId,
        string permission,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(!_deniedPermissions.Contains(permission));
    }
}

public sealed class ModuleCatalogService
{
    private readonly ModuleRegistry _registry;
    private readonly IEntitlementProvider _entitlements;
    private readonly IPermissionProvider _permissions;

    public ModuleCatalogService(
        ModuleRegistry registry,
        IEntitlementProvider entitlements,
        IPermissionProvider permissions)
    {
        _registry = registry;
        _entitlements = entitlements;
        _permissions = permissions;
    }

    public async Task<IReadOnlyList<ModuleCatalogItem>> GetForUserAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var items = new List<ModuleCatalogItem>();

        foreach (var module in _registry.Enabled)
        {
            var state = ModuleAccessState.Available;
            string? reason = null;

            if (!string.IsNullOrWhiteSpace(module.Entitlement) &&
                !await _entitlements.HasEntitlementAsync(userId, module.Entitlement, cancellationToken))
            {
                state = ModuleAccessState.Locked;
                reason = ModuleLockReason.UpgradeRequired;
            }
            else if (module.Permissions is { Count: > 0 })
            {
                foreach (var permission in module.Permissions)
                {
                    if (await _permissions.HasPermissionAsync(userId, permission, cancellationToken))
                    {
                        continue;
                    }

                    state = ModuleAccessState.Locked;
                    reason = ModuleLockReason.PermissionRequired;
                    break;
                }
            }

            items.Add(new ModuleCatalogItem(
                module.Id,
                module.Route,
                module.NameKey,
                module.DescriptionKey,
                module.Icon,
                module.Layout,
                module.Order,
                module.Entitlement,
                module.Permissions,
                state,
                reason));
        }

        return items;
    }
}
