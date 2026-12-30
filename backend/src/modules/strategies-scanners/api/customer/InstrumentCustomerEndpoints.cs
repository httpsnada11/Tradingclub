using MyBackend.Modules.StrategiesScanners.Application;
using MyBackend.Modules.StrategiesScanners.Contracts;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.StrategiesScanners.Api.Customer;

public static class InstrumentCustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerStrategiesScannersApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/strategies-scanners")
            .WithTags("Strategies & Scanners")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("/instruments", async (
            string? assetClass,
            string? q,
            IInstrumentCatalog catalog,
            CancellationToken cancellationToken) =>
        {
            var instruments = await catalog.ListActiveAsync(assetClass, q, cancellationToken);
            return Results.Ok(instruments);
        })
        .WithName("ListActiveInstruments");

        group.MapGet("/instruments/resolve", async (
            string? symbol,
            string? sourceSystem,
            string? brokerServer,
            IInstrumentCatalog catalog,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(symbol))
            {
                return Results.BadRequest(new { error = "Query parameter 'symbol' is required." });
            }

            var normalizedSource = InstrumentValidation.NormalizeSourceSystem(sourceSystem);
            if (!InstrumentValidation.AllowedSourceSystems.Contains(normalizedSource))
            {
                return Results.BadRequest(new { error = $"Unsupported sourceSystem '{sourceSystem}'." });
            }

            var resolved = await catalog.ResolveAsync(
                symbol,
                normalizedSource,
                brokerServer,
                cancellationToken);

            return resolved is null
                ? Results.NotFound(new { error = $"No canonical instrument matches symbol '{symbol.Trim()}'." })
                : Results.Ok(resolved);
        })
        .WithName("ResolveInstrumentSymbol");

        return app;
    }
}
