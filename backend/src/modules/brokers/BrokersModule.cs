using MyBackend.Modules.Brokers.Api.Customer;
using MyBackend.Modules.Brokers.Application;
using MyBackend.Modules.Brokers.Domain;
using MyBackend.Modules.Brokers.Infrastructure;

namespace MyBackend.Modules.Brokers;

public static class BrokersModule
{
    public static IServiceCollection AddBrokersModule(this IServiceCollection services)
    {
        services.AddScoped<IBrokerConnectionStore, EfBrokerConnectionStore>();
        services.AddScoped<IBrokerConnectionService, BrokerConnectionService>();
        services.AddSingleton(new BrokerConnectorOptions());
        services.AddSingleton<IBrokerConnector>(sp => new ResilientBrokerConnector(
            new MockBrokerConnector(sp.GetRequiredService<TimeProvider>()),
            sp.GetRequiredService<BrokerConnectorOptions>(),
            sp.GetRequiredService<TimeProvider>()));
        return services;
    }

    public static IEndpointRouteBuilder MapBrokersModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerBrokersApi();
        return app;
    }
}
