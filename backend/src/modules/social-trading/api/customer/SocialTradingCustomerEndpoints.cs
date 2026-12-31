using Microsoft.AspNetCore.Mvc;
using MyBackend.Modules.SocialTrading.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.SocialTrading.Api.Customer;

public static class SocialTradingCustomerEndpoints
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/social-trading")
            .WithTags("SocialTrading")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly)
            .RequireRateLimiting(SocialTradingRateLimit.PolicyName);

        group.MapGet("/auth-url", HandleAuthUrl);

        return app;
    }

    internal static async Task<IResult> HandleAuthUrl(
        HttpContext httpContext,
        [FromQuery(Name = "accountId")] string? accountId,
        SocialTradingAuthService service,
        ICurrentUser currentUser,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store, private";

        var userId = currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Results.Json(new { error_code = "ACCOUNT_NOT_FOUND" }, statusCode: StatusCodes.Status404NotFound);
        }

        Guid? parsedAccountId = null;
        if (!string.IsNullOrWhiteSpace(accountId))
        {
            parsedAccountId = Guid.TryParse(accountId, out var guid) ? guid : Guid.Empty;
        }

        try
        {
            var outcome = await service.GetAuthUrlAsync(userId, parsedAccountId, cancellationToken).ConfigureAwait(false);
            httpContext.Response.Headers.CacheControl = "no-store, private";
            if (outcome.StatusCode == StatusCodes.Status200OK && !string.IsNullOrWhiteSpace(outcome.Url))
            {
                return Results.Json(new { url = outcome.Url }, statusCode: StatusCodes.Status200OK);
            }

            var code = string.IsNullOrWhiteSpace(outcome.ErrorCode) ? "B2COPY_UPSTREAM_ERROR" : outcome.ErrorCode;
            return Results.Json(new { error_code = code }, statusCode: outcome.StatusCode);
        }
        catch (OperationCanceledException) when (httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = 499;
            return Results.Empty;
        }
    }
}
