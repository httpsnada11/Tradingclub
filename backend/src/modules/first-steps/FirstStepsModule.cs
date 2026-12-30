using MyBackend.Modules.FirstSteps.Api.Customer;
using MyBackend.Modules.FirstSteps.Application;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.FirstSteps;

/// <summary>
/// Public interface of the First Steps onboarding module.
/// Derives real completion status from account verification, live MT5 state
/// (via IBrokerAccountQuery), and persisted user acknowledgements.
/// </summary>
public static class FirstStepsModule
{
    public const string Id = "first-steps";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/first-steps",
        "module.first-steps.name",
        "module.first-steps.description",
        "compass",
        ModuleLayout.AppShell,
        Order: 2,
        Enabled: true);

    public static IServiceCollection AddFirstStepsModule(this IServiceCollection services)
    {
        services.AddScoped<IFirstStepsService, FirstStepsService>();
        return services;
    }

    public static IEndpointRouteBuilder MapFirstStepsModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerFirstStepsApi();
        return app;
    }
}
