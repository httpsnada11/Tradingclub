using Microsoft.Extensions.Options;
using MyBackend.Modules.AiAgent.Api.Admin;
using MyBackend.Modules.AiAgent.Api.Customer;
using MyBackend.Modules.AiAgent.Api.Internal;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.AiAgent;

/// <summary>
/// Public interface of the AI Agent module bridging Tradingclub (.NET) to xmarkets-ai (Python).
/// </summary>
public static class AiAgentModule
{
    public const string Id = "ai-agent";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/ai-agent",
        "module.ai-agent.name",
        "module.ai-agent.description",
        "bot",
        ModuleLayout.AppShell,
        Order: 5,
        Enabled: true);

    public static IServiceCollection AddAiAgentModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AiAgentOptions>(configuration.GetSection(AiAgentOptions.SectionName));
        services.AddHttpClient<AiRuntimeClient>((sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<AiAgentOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl.TrimEnd('/'));
            client.Timeout = TimeSpan.FromSeconds(Math.Max(5, opts.RequestTimeoutSeconds));
        });
        return services;
    }

    public static IEndpointRouteBuilder MapAiAgentModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerAiAgentApi();
        app.MapAdminAiOpsApi();
        app.MapInternalAiCallbackApi();
        app.MapInternalMarketDataApi();
        return app;
    }
}
