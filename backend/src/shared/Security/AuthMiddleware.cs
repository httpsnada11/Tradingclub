using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace MyBackend.Shared.Security;

public sealed class AuthMiddleware
{
    private readonly RequestDelegate _next;

    public AuthMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, CurrentUser currentUser)
    {
        SensitiveHeaders.CaptureAndRedact(context);

        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub") ?? string.Empty;
            var name = context.User.FindFirstValue(ClaimTypes.Name) ?? "User";
            var role = context.User.FindFirstValue(ClaimTypes.Role) ?? UserRoles.Customer;
            var audience = context.User.FindFirstValue("audience") ?? role;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                currentUser.SignIn(userId, name, role, audience);
            }
        }

        await _next(context);
    }
}
