using MyBackend.Shared.Security;

namespace MyBackend.Shared.Modules;

public static class ModuleCatalogEndpoints
{
    /// <summary>
    /// Returns the enabled module manifests for the signed-in customer, including
    /// whether each module is available or locked for that user.
    /// </summary>
    public static IEndpointRouteBuilder MapModuleCatalog(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/modules")
            .WithTags("Modules")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("", GetModules)
            .WithName("GetModules");

        return app;
    }

    private static async Task<IResult> GetModules(
        ICurrentUser currentUser,
        ModuleCatalogService catalog,
        CancellationToken cancellationToken)
    {
        var modules = await catalog.GetForUserAsync(currentUser.UserId, cancellationToken);
        return Results.Ok(modules);
    }
}
