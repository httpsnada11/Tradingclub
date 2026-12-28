using MyBackend.Modules.Dashboard.Api.Customer;
using MyBackend.Modules.Dashboard.Application;
using MyBackend.Modules.Dashboard.Contracts;
using MyBackend.Modules.Dashboard.Domain.Ports;
using MyBackend.Modules.Dashboard.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Dashboard;

/// <summary>
/// Public interface of the dashboard module. Everything outside the module
/// (the composition root, /api/modules, other modules) touches only this class
/// and its <see cref="INewsQuery"/> contract.
/// </summary>
public static class DashboardModule
{
    public const string Id = "dashboard";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/dashboard",
        "module.dashboard.name",
        "module.dashboard.description",
        "dashboard",
        ModuleLayout.AppShell,
        Order: 1,
        Enabled: true);

    public static IServiceCollection AddDashboardModule(this IServiceCollection services)
    {
        services.AddHttpClient<FinnhubNewsProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClub-XMarkets/2.0");
        });
        services.AddHttpClient<ZoomUpcomingEventsProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClub-XMarkets/2.0");
        });

        services.AddSingleton<IBrokerStatusProvider, UnlinkedBrokerStatusProvider>();
        services.AddSingleton<INewsProvider>(sp => sp.GetRequiredService<FinnhubNewsProvider>());
        services.AddSingleton<INewsQuery, NewsQuery>();
        services.AddScoped<ICalendarTickerProvider, CalendarQueryTickerProvider>();
        services.AddScoped<IFeedProvider, LiveFeedProvider>();
        services.AddSingleton<IUpcomingEventsProvider>(sp => sp.GetRequiredService<ZoomUpcomingEventsProvider>());
        services.AddScoped<IDashboardService, DashboardService>();

        return services;
    }

    public static IEndpointRouteBuilder MapDashboardModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerDashboardApi();
        return app;
    }
}
