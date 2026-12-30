using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Application;
using MyBackend.Modules.Journal.Domain;
using MyBackend.Modules.Journal.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Journal;

public static class JournalModule
{
    public const string Id = "journal";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/journal",
        "module.journal.name",
        "module.journal.description",
        "journal",
        ModuleLayout.AppShell,
        Order: 3,
        Enabled: true);

    public static IServiceCollection AddJournalModule(this IServiceCollection services)
    {
        services.AddScoped<IJournalStore, EfJournalStore>();
        services.AddScoped<IJournalService, JournalService>();
        return services;
    }

    public static IEndpointRouteBuilder MapJournalModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerJournalApi();
        return app;
    }
}
