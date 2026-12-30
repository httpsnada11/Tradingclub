using MyBackend.Modules.StrategiesScanners.Api.Admin;
using MyBackend.Modules.StrategiesScanners.Api.Customer;
using MyBackend.Modules.StrategiesScanners.Application;
using MyBackend.Modules.StrategiesScanners.Contracts;
using MyBackend.Modules.StrategiesScanners.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.StrategiesScanners;

/// <summary>
/// Public interface of the Strategies &amp; Scanners module, including the
/// XM-056 canonical Instrument Master &amp; Symbol Mapping catalog.
/// </summary>
public static class StrategiesScannersModule
{
    public const string Id = "strategies-scanners";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/strategies-scanners",
        "module.strategies-scanners.name",
        "module.strategies-scanners.description",
        "radar",
        ModuleLayout.AppShell,
        Order: 22,
        Enabled: true);

    public static IServiceCollection AddStrategiesScannersModule(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<IInstrumentCatalog, InstrumentCatalogService>();
        services.AddScoped<InstrumentSeedService>();
        return services;
    }

    public static IEndpointRouteBuilder MapStrategiesScannersModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerStrategiesScannersApi();
        app.MapAdminInstrumentApi();
        return app;
    }
}
