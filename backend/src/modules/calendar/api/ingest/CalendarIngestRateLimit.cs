using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace MyBackend.Modules.Calendar.Api.Ingest;

public static class CalendarIngestRateLimit
{
    public const string PolicyName = "calendar-ingest";
    public const string HealthPolicyName = "calendar-health";

    public static IServiceCollection AddCalendarIngestRateLimiter(
        this IServiceCollection services,
        CalendarIngestOptions options)
    {
        var permitLimit = Math.Max(1, options.RateLimitPerMinute);
        var window = TimeSpan.FromSeconds(Math.Max(1, options.RateWindowSeconds));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(PolicyName, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = window,
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));

            limiter.AddPolicy(HealthPolicyName, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));
        });

        return services;
    }
}
