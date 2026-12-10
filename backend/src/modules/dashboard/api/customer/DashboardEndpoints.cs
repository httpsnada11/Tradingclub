using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Dashboard.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Dashboard.Api.Customer;

public static class CustomerDashboardEndpoints
{
    private const int DefaultUpcomingTake = 5;
    private const int MaxFeedPageSize = 50;

    public static IEndpointRouteBuilder MapCustomerDashboardApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/dashboard")
            .WithTags("Dashboard (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/summary", GetSummary)
            .WithName("GetDashboardSummary");

        group.MapGet("/ticker", GetTicker)
            .WithName("GetDashboardTicker");

        group.MapGet("/feed", GetFeed)
            .WithName("GetDashboardFeed");

        group.MapGet("/events/upcoming", GetUpcomingEvents)
            .WithName("GetUpcomingEvents");

        return app;
    }

    private static async Task<IResult> GetSummary(
        ICurrentUser currentUser,
        IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        var greeting = await dashboard.GetSummaryAsync(
            currentUser.UserId,
            currentUser.DisplayName,
            cancellationToken);

        return Results.Ok(greeting.ToResponse());
    }

    private static async Task<IResult> GetTicker(
        IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        var ticker = await dashboard.GetTickerAsync(cancellationToken);
        return Results.Ok(ticker.ToResponse());
    }

    private static async Task<IResult> GetFeed(
        [AsParameters] FeedQuery query,
        IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        var errors = ValidateFeed(query);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var page = await dashboard.GetFeedAsync(query.Page, query.PageSize, cancellationToken);
        return Results.Ok(page.ToResponse());
    }

    private static async Task<IResult> GetUpcomingEvents(
        IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        var events = await dashboard.GetUpcomingEventsAsync(DefaultUpcomingTake, cancellationToken);
        return Results.Ok(events.ToResponse());
    }

    private static Dictionary<string, string[]> ValidateFeed(FeedQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.Page < 1)
        {
            errors["page"] = new[] { "Page must be at least 1." };
        }

        if (query.PageSize is < 1 or > MaxFeedPageSize)
        {
            errors["pageSize"] = new[] { $"PageSize must be between 1 and {MaxFeedPageSize}." };
        }

        return errors;
    }
}
