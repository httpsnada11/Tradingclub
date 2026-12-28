using MyBackend.Modules.Broker.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Broker.Api.Admin;

public static class AdminMt5Api
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/mt5")
            .WithTags("MT5 Accounts (admin)")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapGet("/accounts", async (Mt5AccountService service, CancellationToken ct) =>
        {
            var accounts = await service.ListAllForAdminAsync(ct);
            return Results.Ok(new { accounts });
        });

        return app;
    }
}
