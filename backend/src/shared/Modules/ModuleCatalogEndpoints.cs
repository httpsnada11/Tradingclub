using MyBackend.Shared.Security;

namespace MyBackend.Shared.Modules;

public static class ModuleCatalogEndpoints
{
    /// <summary>
    /// Returns the enabled module manifests. The customer App Shell uses this to
    /// build the Apps menu without hardcoding module routes.
    /// </summary>
    public static IEndpointRouteBuilder MapModuleCatalog(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/modules")
            .WithTags("Modules")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("", (ModuleRegistry registry) => Results.Ok(registry.Enabled))
            .WithName("GetModules");

        return app;
    }
}
