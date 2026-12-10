using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Shared.Modules;

namespace MyBackend.Modules.Calendar;

public sealed record EconomicCalendarEvent(
    string Id,
    string Currency,
    string Event,
    string? Forecast,
    DateTimeOffset Time);

/// <summary>
/// Public calendar read contract. Other modules, including the dashboard ticker,
/// may depend on this interface but must not import the calendar module's
/// application, domain or infrastructure internals.
/// </summary>
public interface ICalendarFeed
{
    Task<IReadOnlyList<EconomicCalendarEvent>> GetUpcomingAsync(
        int take,
        CancellationToken cancellationToken);
}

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

    public static IServiceCollection AddCalendarModule(this IServiceCollection services)
    {
        services.AddSingleton<ICalendarFeed, InMemoryCalendarFeed>();
        return services;
    }
}
