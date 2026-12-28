using System.Net;
using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.Events.Application;
using MyBackend.Modules.Events.Domain;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Events.Api.Customer;

public static class EventEndpointErrors
{
    public static bool IsKnown(Exception exception) => exception is
        EventsValidationException
        or EventsNotFoundException
        or EventNotFoundException
        or EventConflictException
        or EventZoomConflictException
        or EventZoomPersistenceException
        or EventZoomRemoteException;

    public static IResult ToProblem(Exception exception) => exception switch
    {
        EventsValidationException validation => Results.ValidationProblem(
            validation.Errors.ToDictionary(pair => pair.Key, pair => pair.Value)),
        EventsNotFoundException notFound => Results.Problem(
            title: "Event not found",
            detail: notFound.Message,
            statusCode: StatusCodes.Status404NotFound),
        EventNotFoundException notFound => Results.Problem(
            title: "Event not found",
            detail: notFound.Message,
            statusCode: StatusCodes.Status404NotFound),
        EventConflictException conflict => Results.Problem(
            title: "Event conflict",
            detail: conflict.Message,
            statusCode: StatusCodes.Status409Conflict),
        EventZoomConflictException conflict => Results.Problem(
            title: "Zoom conflict",
            detail: conflict.Message,
            statusCode: StatusCodes.Status409Conflict),
        EventZoomPersistenceException persistence => Results.Problem(
            title: "Zoom state unavailable",
            detail: persistence.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable),
        EventZoomRemoteException remote => Results.Problem(
            title: "Zoom unavailable",
            detail: remote.Message,
            statusCode: RemoteStatus(remote)),
        _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError)
    };

    private static int RemoteStatus(EventZoomRemoteException remote)
    {
        if (remote.ZoomErrorCode == "timeout")
        {
            return StatusCodes.Status504GatewayTimeout;
        }

        if (remote.ZoomErrorCode == "zoom_not_configured")
        {
            return StatusCodes.Status503ServiceUnavailable;
        }

        if (remote.ZoomErrorCode == "zoom_auth_failed")
        {
            return StatusCodes.Status502BadGateway;
        }

        return remote.ZoomStatusCode switch
        {
            HttpStatusCode.NotFound => StatusCodes.Status409Conflict,
            HttpStatusCode.RequestTimeout => StatusCodes.Status504GatewayTimeout,
            HttpStatusCode.TooManyRequests => StatusCodes.Status503ServiceUnavailable,
            HttpStatusCode.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
            { } status when (int)status >= 500 => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status502BadGateway
        };
    }
}

public static class CustomerEventEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEventsApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/events")
            .WithTags("Events (customer)")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("", ListEvents)
            .WithName("GetCustomerEvents");

        group.MapGet("/{slug}", GetEvent)
            .WithName("GetCustomerEventBySlug");

        group.MapPost("/{eventId:guid}/registrations", Register)
            .WithName("RegisterForCustomerEvent");

        group.MapDelete("/{eventId:guid}/registrations/me", CancelRegistration)
            .WithName("CancelMyCustomerEventRegistration");

        return app;
    }

    private static async Task<IResult> ListEvents(
        [AsParameters] EventListQuery query,
        ICurrentUser currentUser,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.ListEventsAsync(query, currentUser.UserId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> GetEvent(
        string slug,
        ICurrentUser currentUser,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.GetEventAsync(slug, currentUser.UserId, cancellationToken);
            return Results.Ok(result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> Register(
        Guid eventId,
        [FromBody] RegisterForEventRequest request,
        ICurrentUser currentUser,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await events.RegisterAsync(eventId, request, currentUser.UserId, cancellationToken);
            return Results.Created($"/api/events/{eventId}/registrations/me", result);
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }

    private static async Task<IResult> CancelRegistration(
        Guid eventId,
        ICurrentUser currentUser,
        IEventsService events,
        CancellationToken cancellationToken)
    {
        try
        {
            await events.CancelRegistrationAsync(eventId, currentUser.UserId, cancellationToken);
            return Results.NoContent();
        }
        catch (Exception exception) when (EventEndpointErrors.IsKnown(exception))
        {
            return EventEndpointErrors.ToProblem(exception);
        }
    }
}
