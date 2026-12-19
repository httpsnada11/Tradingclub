using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.News.Api.Customer;

public static class NewsRateLimit
{
    public const string PolicyName = "news-customer";

    public static IServiceCollection AddNewsRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(PolicyName, httpContext =>
            {
                var key = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anon";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });
        return services;
    }
}
