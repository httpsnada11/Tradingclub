using MyBackend.Modules.Dashboard.Api.Customer;
using MyBackend.Modules.Dashboard.Application;
using MyBackend.Modules.Dashboard.Domain.Ports;
using MyBackend.Modules.Dashboard.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Dashboard;

/// <summary>
/// Public interface of the dashboard module. Everything outside the module
/// (the composition root, /api/modules, other modules) touches only this class.
/// Extractable into its own service by moving this folder and its registrations.
/// </summary>
public static class DashboardModule
{
    public const string Id = "dashboard";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "Dashboard",
        "dashboard",
        "/dashboard",
        ModuleLayout.AppShell,
        Array.Empty<string>(),
        Enabled: true,
        Description: "Your trading club home base: news, calendar, events and shortcuts.");

    public static IServiceCollection AddDashboardModule(this IServiceCollection services)
    {
        services.AddSingleton<IBrokerStatusProvider, InMemoryBrokerStatusProvider>();
        services.AddSingleton<INewsProvider, InMemoryNewsProvider>();
        services.AddSingleton<IEconomicCalendarProvider, InMemoryEconomicCalendarProvider>();
        services.AddSingleton<IFeedProvider, InMemoryFeedProvider>();
        services.AddSingleton<IUpcomingEventsProvider, InMemoryUpcomingEventsProvider>();
        services.AddScoped<IDashboardService, DashboardService>();

        return services;
    }

    public static IEndpointRouteBuilder MapDashboardModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerDashboardApi();
        return app;
    }
}
