using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Calendar.Api.Customer;

public static class CustomerCalendarEndpoints
{
    public static IEndpointRouteBuilder MapCustomerCalendarApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/calendar")
            .WithTags("Calendar (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/events", GetEvents)
            .WithName("GetCalendarEvents");

        group.MapGet("/days", GetDays)
            .WithName("GetCalendarDays");

        group.MapGet("/next-high-impact", GetNextHighImpact)
            .WithName("GetNextHighImpact");

        group.MapGet("/status", GetStatus)
            .WithName("GetCalendarStatus");

        return app;
    }

    private static async Task<IResult> GetEvents(
        [AsParameters] CalendarEventsQuery query,
        ICalendarService calendar,
        CancellationToken cancellationToken)
    {
        var errors = CalendarValidation.ValidateEventsRange(query.From, query.To);

        if (!CalendarValidation.TryParseImpact(query.Impact, out var impact))
        {
            errors["impact"] = new[] { "impact must be one of: low, medium, high." };
        }

        if (!CalendarValidation.IsValidCurrency(query.Currency))
        {
            errors["currency"] = new[] { "currency must be an ISO code or GLOBAL." };
        }

        if (!CalendarValidation.IsValidLanguage(query.Lang))
        {
            errors["lang"] = new[] { "lang must be en or es." };
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var events = await calendar.GetEventsAsync(
            query.From!.Value,
            query.To!.Value,
            impact,
            query.Currency,
            cancellationToken);

        return Results.Ok(events.Select(item => item.ToDto()).ToList());
    }

    private static async Task<IResult> GetDays(
        [AsParameters] CalendarDaysQuery query,
        ICalendarService calendar,
        CancellationToken cancellationToken)
    {
        var errors = CalendarValidation.ValidateDaysRange(query.From, query.To);

        if (!CalendarValidation.TryResolveTimeZone(query.Tz, out var timeZone))
        {
            errors["tz"] = new[] { "tz must be a valid IANA time zone." };
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var days = await calendar.GetDailyCountsAsync(
            query.From!.Value,
            query.To!.Value,
            timeZone,
            cancellationToken);

        return Results.Ok(days.Select(item => item.ToDto()).ToList());
    }

    private static async Task<IResult> GetNextHighImpact(
        ICalendarService calendar,
        CancellationToken cancellationToken)
    {
        var next = await calendar.GetNextHighImpactAsync(cancellationToken);
        return Results.Ok(next?.ToDto());
    }

    private static async Task<IResult> GetStatus(
        ICalendarStatusService status,
        CancellationToken cancellationToken)
    {
        var result = await status.GetStatusAsync(cancellationToken);
        return Results.Ok(new CalendarStatusDto(
            result.LastReceivedUtc?.UtcDateTime,
            result.Stale));
    }
}
