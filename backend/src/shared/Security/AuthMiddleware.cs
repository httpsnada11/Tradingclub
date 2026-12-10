using System.Security.Claims;

namespace MyBackend.Shared.Security;

/// <summary>
/// Placeholder auth for the modular monolith. It trusts the demo headers the web
/// client sends and can be swapped for real token validation without touching
/// any module: modules only depend on <see cref="ICurrentUser"/>.
/// </summary>
public sealed class AuthMiddleware
{
    private const string UserIdHeader = "X-User-Id";
    private const string UserNameHeader = "X-User-Name";
    private const string UserRoleHeader = "X-User-Role";
    private const string UserAudienceHeader = "X-User-Audience";
    private const string ClaimsIssuer = "DemoHeaders";

    private readonly RequestDelegate _next;

    public AuthMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, CurrentUser currentUser)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await _next(context);
            return;
        }

        var userId = context.Request.Headers[UserIdHeader].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(userId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = $"Missing {UserIdHeader} header." });
            return;
        }

        var displayName = context.Request.Headers[UserNameHeader].FirstOrDefault();
        var role = context.Request.Headers[UserRoleHeader].FirstOrDefault();
        var audience = context.Request.Headers[UserAudienceHeader].FirstOrDefault();
        currentUser.SignIn(
            userId,
            string.IsNullOrWhiteSpace(displayName) ? "Trader" : displayName,
            string.IsNullOrWhiteSpace(role) ? UserRoles.Customer : role,
            string.IsNullOrWhiteSpace(audience) ? null : audience);

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, currentUser.UserId),
                new Claim(ClaimTypes.Name, currentUser.DisplayName),
                new Claim(ClaimTypes.Role, currentUser.Role),
                new Claim("aud", currentUser.Audience),
            },
            authenticationType: ClaimsIssuer));

        await _next(context);
    }
}
