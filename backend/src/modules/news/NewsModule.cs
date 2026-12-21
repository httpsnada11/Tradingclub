using System.Net;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Api.Customer;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Contracts;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Modules.News.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.News;

public static class NewsModule
{
    public const string Id = "news";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/news",
        "module.news.name",
        "module.news.description",
        "news",
        ModuleLayout.AppShell,
        Order: 6,
        Enabled: true);

    public static IServiceCollection AddNewsModule(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddOptions<NewsOptions>();
        if (configuration is not null)
            services.Configure<NewsOptions>(configuration.GetSection(NewsOptions.SectionName));

        services.AddScoped<INewsStore, EfNewsStore>();
        services.AddScoped<INewsService, NewsService>();
        services.AddScoped<INewsQuery>(sp => (INewsQuery)sp.GetRequiredService<INewsService>());
        services.AddScoped<INewsSyncService, NewsSyncService>();
        services.AddSingleton<InMemoryNewsProvider>();
        services.AddSingleton<FinnhubNewsProvider>();
        services.AddSingleton<INewsCoverSource, CointelegraphRssCoverSource>();
        services.AddHttpClient(CointelegraphRssCoverSource.HttpClientName, (_, client) =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClubNewsBot/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/rss+xml, application/xml;q=0.9, text/xml;q=0.8");
            client.MaxResponseContentBufferSize = 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });
        services.AddHttpClient(FinnhubNewsProvider.HttpClientName, (serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<NewsOptions>>().Value.Finnhub;
            var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "https://finnhub.io/api/v1/" : options.BaseUrl.Trim();
            if (!baseUrl.EndsWith('/')) baseUrl += "/";
            client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 2, 60));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClubNews/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            client.MaxResponseContentBufferSize = Math.Clamp(options.MaxResponseBytes, 64 * 1024, 10 * 1024 * 1024);
        }).ConfigurePrimaryHttpMessageHandler(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<NewsOptions>>().Value.Finnhub;
            return new HttpClientHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
        });

        services.AddSingleton<INewsProvider>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<NewsOptions>>().Value;
            return string.Equals(options.Provider, "Finnhub", StringComparison.OrdinalIgnoreCase)
                ? serviceProvider.GetRequiredService<FinnhubNewsProvider>()
                : serviceProvider.GetRequiredService<InMemoryNewsProvider>();
        });

        services.AddHostedService<NewsSyncHostedService>();
        services.AddNewsRateLimiter();
        return services;
    }

    public static IEndpointRouteBuilder MapNewsModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerNewsApi();
        return app;
    }
}
