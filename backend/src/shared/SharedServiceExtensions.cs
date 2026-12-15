using MyBackend.Shared.Audit;
using MyBackend.Shared.Events;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;

namespace MyBackend.Shared;

public static class SharedServiceExtensions
{
    public static IServiceCollection AddPlatformShared(this IServiceCollection services, IConfiguration config)
    {
        services.AddSharedSecurity(config);
        services.AddSingleton<IAuditLog, InMemoryAuditLog>();
        services.AddSingleton<IEventBus, InProcessEventBus>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IEntitlementProvider>(_ => new InMemoryEntitlementProvider());
        services.AddSingleton<IPermissionProvider>(_ => new InMemoryPermissionProvider());
        services.AddScoped<ModuleCatalogService>();
        return services;
    }
}
