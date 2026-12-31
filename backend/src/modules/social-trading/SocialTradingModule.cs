using System.Net;
using Microsoft.Extensions.Options;
using MyBackend.Modules.SocialTrading.Api;
using MyBackend.Modules.SocialTrading.Api.Customer;
using MyBackend.Modules.SocialTrading.Application;
using MyBackend.Modules.SocialTrading.Infrastructure;

namespace MyBackend.Modules.SocialTrading;

public static class SocialTradingModule
{
    public static IServiceCollection AddSocialTradingModule(this IServiceCollection services)
    {
        services.AddOptions<SocialTradingB2CopyOptions>()
            .BindConfiguration(SocialTradingB2CopyOptions.SectionName);

        services.AddSocialTradingRateLimiting();
        services.AddScoped<SocialTradingAuthService>();
        services.AddScoped<IMt5OwnershipVerifier, DefaultMt5OwnershipVerifier>();

        services.AddHttpClient(StandaloneB2CopyAuthClient.HttpClientName, (serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptionsMonitor<SocialTradingB2CopyOptions>>().CurrentValue;
            // Timeout is also enforced per-request with a linked CTS; this is a safe outer bound.
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.EffectiveTimeoutSeconds() + 2, 4, 30));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClubSocialTrading/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            client.MaxResponseContentBufferSize = 64 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false
        });

        services.AddScoped<IB2CopyAuthClient, StandaloneB2CopyAuthClient>();

        return services;
    }

    public static IEndpointRouteBuilder MapSocialTradingModule(this IEndpointRouteBuilder app)
    {
        SocialTradingCustomerEndpoints.Map(app);
        return app;
    }
}
