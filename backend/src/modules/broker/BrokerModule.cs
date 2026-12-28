using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using MyBackend.Modules.Broker.Api.Admin;
using MyBackend.Modules.Broker.Api.Bridge;
using MyBackend.Modules.Broker.Api.Customer;
using MyBackend.Modules.Broker.Api.Internal;
using MyBackend.Modules.Broker.Application;
using MyBackend.Modules.Broker.Contracts;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Modules.Dashboard.Domain.Ports;

namespace MyBackend.Modules.Broker;

/// <summary>
/// Public interface of the Broker (Multi-Account MT5 &amp; Web Trading) module.
/// Leaves CalendarModule and TradingClubCalendarBridge untouched.
/// </summary>
public static class BrokerModule
{
    public const string Id = "broker";

    public static IServiceCollection AddBrokerModule(this IServiceCollection services)
    {
        services.AddScoped<IBrokerAccountQuery, BrokerAccountQuery>();
        services.AddScoped<IBrokerStatusProvider, LiveBrokerStatusProvider>();
        services.AddScoped<Mt5AccountService>();
        services.AddScoped<Mt5SyncService>();
        services.AddScoped<TradeCommandService>();
        services.AddHostedService<CommandExpiryBackgroundService>();

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(Mt5BridgeApi.RateLimitPolicyName, httpContext =>
            {
                var key = Mt5ApiKeyHelper.ExtractBearerKey(httpContext)
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"mt5:{key}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 120,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    });
            });
        });

        return services;
    }

    public static IEndpointRouteBuilder MapBrokerModule(this IEndpointRouteBuilder app)
    {
        CustomerMt5Api.Map(app);
        Mt5BridgeApi.Map(app);
        AdminMt5Api.Map(app);
        InternalTradesApi.Map(app);
        InternalAccountSnapshotApi.Map(app);
        return app;
    }
}
