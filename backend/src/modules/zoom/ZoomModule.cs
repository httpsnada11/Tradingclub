using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyBackend.Modules.Zoom.Domain.Ports;
using MyBackend.Modules.Zoom.Infrastructure;

namespace MyBackend.Modules.Zoom;

public static class ZoomModule
{
    public const string Id = "zoom";

    public static IServiceCollection AddZoomModule(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        services.AddOptions<ZoomOptions>();
        if (configuration is not null)
        {
            services.Configure<ZoomOptions>(configuration.GetSection(ZoomOptions.SectionName));
        }

        services.AddHttpClient(ZoomTokenProvider.HttpClientName);
        services.AddHttpClient(ZoomApiClient.HttpClientName, (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<ZoomOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(Math.Max(1, options.ApiTimeoutSeconds));
        });
        services.AddSingleton<IZoomTokenProvider, ZoomTokenProvider>();
        services.AddSingleton<IZoomApiClient, ZoomApiClient>();
        return services;
    }
}
