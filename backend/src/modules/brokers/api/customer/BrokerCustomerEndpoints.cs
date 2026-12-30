using MyBackend.Modules.Brokers.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Brokers.Api.Customer;

public static class BrokerCustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerBrokersApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/brokers/connections")
            .WithTags("Brokers")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("", List);
        group.MapGet("/{id:guid}", Get);
        group.MapPost("", Create);
        group.MapPost("/{id:guid}/rotate-key", RotateKey);
        group.MapPost("/{id:guid}/disconnect", Disconnect);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<IResult> List(
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken) =>
        Results.Ok(await service.ListAsync(currentUser.UserId, cancellationToken));

    private static async Task<IResult> Get(
        Guid id,
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken)
    {
        var item = await service.GetAsync(currentUser.UserId, id, cancellationToken);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> Create(
        CreateBrokerConnectionRequest request,
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(currentUser.UserId, request, cancellationToken);
        return result.Status switch
        {
            BrokerServiceStatus.Ok => Results.Created($"/api/brokers/connections/{result.Value!.Id}", result.Value),
            BrokerServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            BrokerServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> RotateKey(
        Guid id,
        RotateBrokerKeyRequest request,
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken)
    {
        var result = await service.RotateKeyAsync(currentUser.UserId, id, request, cancellationToken);
        return result.Status switch
        {
            BrokerServiceStatus.Ok => Results.Ok(result.Value),
            BrokerServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            BrokerServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> Disconnect(
        Guid id,
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken)
    {
        var result = await service.DisconnectAsync(currentUser.UserId, id, cancellationToken);
        return result.Status == BrokerServiceStatus.Ok ? Results.Ok(result.Value) : Results.NotFound();
    }

    private static async Task<IResult> Delete(
        Guid id,
        ICurrentUser currentUser,
        IBrokerConnectionService service,
        CancellationToken cancellationToken)
    {
        var result = await service.DeleteAsync(currentUser.UserId, id, cancellationToken);
        return result.Status switch
        {
            BrokerServiceStatus.Ok => Results.NoContent(),
            BrokerServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }
}
