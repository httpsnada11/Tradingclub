using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace MyBackend.Modules.SocialTrading.Api;

public static class SocialTradingRateLimit
{
    public const string PolicyName = "social-trading-auth-url";

    public static IServiceCollection AddSocialTradingRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, context =>
            {
                var opt = context.RequestServices.GetRequiredService<IOptionsMonitor<SocialTradingB2CopyOptions>>().CurrentValue;
                var permitLimit = opt.EffectiveRateLimitPerMinute();
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
            });
            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers.CacheControl = "no-store, private";
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync("{\"error_code\":\"RATE_LIMITED\"}", token);
            };
        });

        return services;
    }
}
