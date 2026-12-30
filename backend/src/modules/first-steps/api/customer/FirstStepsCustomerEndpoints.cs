using MyBackend.Modules.FirstSteps.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.FirstSteps.Api.Customer;

public static class FirstStepsCustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerFirstStepsApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/first-steps")
            .WithTags("First Steps")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/", async (
            ICurrentUser currentUser,
            IFirstStepsService service,
            CancellationToken cancellationToken) =>
        {
            var summary = await service.GetForUserAsync(currentUser.UserId, cancellationToken);
            return Results.Ok(summary);
        })
        .WithName("GetFirstSteps");

        group.MapPost("/steps/{stepId}/acknowledge", async (
            string stepId,
            ICurrentUser currentUser,
            IFirstStepsService service,
            CancellationToken cancellationToken) =>
        {
            var (found, autoTracked, summary) = await service.AcknowledgeStepAsync(
                currentUser.UserId,
                stepId,
                cancellationToken);

            if (!found)
            {
                return Results.NotFound(new { error = $"Unknown onboarding step '{stepId}'." });
            }

            if (autoTracked)
            {
                return Results.BadRequest(new { error = $"Step '{stepId}' is tracked automatically and cannot be manually marked." });
            }

            return Results.Ok(summary);
        })
        .WithName("AcknowledgeFirstStep");

        return app;
    }
}
