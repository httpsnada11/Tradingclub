using MyBackend.Modules.Calendar.Api.Customer;
using MyBackend.Modules.Calendar.Api.Ingest;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Contracts;
using MyBackend.Modules.Calendar.Domain.Ports;
using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Shared.Modules;
using Microsoft.Extensions.Options;

namespace MyBackend.Modules.Calendar;

/// <summary>
/// Public interface of the calendar module. The composition root and other
/// modules touch only this class and the <see cref="ICalendarQuery"/> contract;
/// application, domain and infrastructure stay internal to the module.
/// </summary>
public static class CalendarModule
{
    public const string Id = "calendar";

    public static ModuleManifest Manifest { get; } = new(
        Id,
        "/calendar",
        "module.calendar.name",
        "module.calendar.description",
        "calendar",
        ModuleLayout.AppShell,
        Order: 15,
        Enabled: true);

    public static IServiceCollection AddCalendarModule(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        services.AddOptions<CalendarOptions>();
        if (configuration is not null)
        {
            services.Configure<CalendarOptions>(configuration.GetSection(CalendarOptions.SectionName));
        }

        var options = new CalendarOptions();
        configuration?.GetSection(CalendarOptions.SectionName).Bind(options);

        services.AddScoped<ICalendarEventStore, EfCalendarEventStore>();
        services.AddScoped<ICalendarIngestService, CalendarIngestService>();
        services.AddScoped<ICalendarStatusService, CalendarStatusService>();
        services.AddScoped<MetaQuotesDbEventProvider>();
        services.AddCalendarIngestRateLimiter(options.Ingest);

        var provider = options.Provider?.Trim();
        if (string.Equals(provider, CalendarOptions.MetaQuotesProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEconomicEventProvider>(serviceProvider =>
                serviceProvider.GetRequiredService<MetaQuotesDbEventProvider>());
        }
        else if (string.Equals(provider, CalendarOptions.ShowMyTradesProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<ShowMyTradesEconomicEventProvider>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("TradingClub-XMarkets/2.0");
            });
            services.AddSingleton<IEconomicEventProvider>(serviceProvider =>
                serviceProvider.GetRequiredService<ShowMyTradesEconomicEventProvider>());
        }
        else if (string.IsNullOrEmpty(provider)
            || string.Equals(provider, CalendarOptions.MockProvider, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<InMemoryEconomicEventProvider>();
            services.AddSingleton<IEconomicEventProvider>(serviceProvider =>
                new CachingEconomicEventProvider(
                    serviceProvider.GetRequiredService<InMemoryEconomicEventProvider>(),
                    serviceProvider.GetRequiredService<TimeProvider>()));
        }
        else
        {
            throw new InvalidOperationException(
                $"Unsupported {CalendarOptions.SectionName}:Provider '{options.Provider}'. " +
                $"Use '{CalendarOptions.MockProvider}', '{CalendarOptions.MetaQuotesProvider}', " +
                $"or '{CalendarOptions.ShowMyTradesProvider}'.");
        }

        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<ICalendarQuery, CalendarQuery>();

        return services;
    }

    public static IEndpointRouteBuilder MapCalendarModule(this IEndpointRouteBuilder app)
    {
        app.MapCustomerCalendarApi();
        app.MapCalendarIngestApi();

        app.MapGet("/api/calendar/health", async (
                ICalendarStatusService status,
                IOptions<CalendarOptions> options,
                CancellationToken cancellationToken) =>
            {
                var provider = options.Value.Provider?.Trim() ?? string.Empty;
                var isMetaQuotes = string.Equals(provider, CalendarOptions.MetaQuotesProvider, StringComparison.OrdinalIgnoreCase);
                if (!isMetaQuotes)
                {
                    return Results.Ok(new { provider, stale = false });
                }

                var result = await status.GetStatusAsync(cancellationToken);
                return result.Stale
                    ? Results.Json(new { provider, stale = true }, statusCode: StatusCodes.Status503ServiceUnavailable)
                    : Results.Ok(new { provider, stale = false });
            })
            .WithTags("Calendar (health)")
            .WithName("GetCalendarHealth")
            .RequireRateLimiting(CalendarIngestRateLimit.HealthPolicyName)
            .AllowAnonymous();

        return app;
    }
}
