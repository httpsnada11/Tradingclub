using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MyBackend.Shared.Security;

/// <summary>
/// Audience policies. Each module's api/customer group uses
/// <see cref="CustomerOnly"/> and each api/admin group uses
/// <see cref="AdminOnly"/>, so a new endpoint cannot accidentally ship without
/// an audience guard.
/// </summary>
public static class AuthorizationPolicies
{
    public const string CustomerOnly = "CustomerOnly";
    public const string AdminOnly = "AdminOnly";

    public static IServiceCollection AddAudienceAuthorization(this IServiceCollection services)
    {
        // The demo middleware authenticates from headers and sets HttpContext.User.
        // This no-op scheme exists so authorization can return a correct 403
        // without requiring a real token validation scheme yet.
        services
            .AddAuthentication(DemoAuthenticationDefaults.Scheme)
            .AddScheme<AuthenticationSchemeOptions, DemoAuthenticationHandler>(
                DemoAuthenticationDefaults.Scheme,
                _ => { });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(CustomerOnly, policy => policy
                .AddRequirements(new AudienceRequirement(UserRoles.Customer, UserAudiences.Customer)));

            options.AddPolicy(AdminOnly, policy => policy
                .AddRequirements(new AudienceRequirement(UserRoles.Admin, UserAudiences.Admin)));
        });

        services.AddScoped<IAuthorizationHandler, AudienceAuthorizationHandler>();
        return services;
    }
}

public static class DemoAuthenticationDefaults
{
    public const string Scheme = "DemoHeaders";
}

public sealed class DemoAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public DemoAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());
}

public sealed record AudienceRequirement(string Role, string Audience) : IAuthorizationRequirement;

public sealed class AudienceAuthorizationHandler : AuthorizationHandler<AudienceRequirement>
{
    private readonly ICurrentUser _currentUser;

    public AudienceAuthorizationHandler(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AudienceRequirement requirement)
    {
        if (_currentUser.IsAuthenticated &&
            string.Equals(_currentUser.Role, requirement.Role, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_currentUser.Audience, requirement.Audience, StringComparison.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
