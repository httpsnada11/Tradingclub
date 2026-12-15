using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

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

    public static IServiceCollection AddAudienceAuthorization(this IServiceCollection services, IConfiguration config)
    {
        var key = config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key missing");
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = config["Jwt:Issuer"],
                    ValidAudience = config["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(CustomerOnly, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new AudienceRequirement(UserRoles.Customer, UserAudiences.Customer)));

            options.AddPolicy(AdminOnly, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new AudienceRequirement(UserRoles.Admin, UserAudiences.Admin)));
        });

        services.AddScoped<IAuthorizationHandler, AudienceAuthorizationHandler>();
        return services;
    }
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
        var role = _currentUser.IsAuthenticated ? _currentUser.Role : context.User.FindFirstValue(ClaimTypes.Role);
        var audience = _currentUser.IsAuthenticated ? _currentUser.Audience : context.User.FindFirstValue("audience");

        if (context.User.Identity?.IsAuthenticated == true &&
            string.Equals(role, requirement.Role, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(audience, requirement.Audience, StringComparison.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
