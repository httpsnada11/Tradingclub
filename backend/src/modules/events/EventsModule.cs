using MyBackend.Modules.Events.Api.Admin;
using MyBackend.Modules.Events.Api.Customer;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain.Ports;
using MyBackend.Modules.Events.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Events;

public static class EventsModule
{
    public const string Id = "events";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/events",
        "module.events.name",
        "module.events.description",
        "ticket",
        ModuleLayout.AppShell,
        Order: 13,
        Enabled: true);

    public static IServiceCollection AddEventsModule(this IServiceCollection services)
    {
        services.AddScoped<IEventStore, EfEventStore>();
        services.AddScoped<IEventsService, EventsService>();
        services.AddScoped<IEventsZoomService, EventsZoomService>();
        return services;
    }

    public static IEndpointRouteBuilder MapEventsModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerEventsApi();
        app.MapAdminEventsApi();
        return app;
    }
}
