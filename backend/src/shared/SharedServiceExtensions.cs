using MyBackend.Shared.Audit;
using MyBackend.Shared.Events;
using MyBackend.Shared.Security;

namespace MyBackend.Shared;

public static class SharedServiceExtensions
{
    public static IServiceCollection AddPlatformShared(this IServiceCollection services)
    {
        services.AddSharedSecurity();
        services.AddSingleton<IAuditLog, InMemoryAuditLog>();
        services.AddSingleton<IEventBus, InProcessEventBus>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
