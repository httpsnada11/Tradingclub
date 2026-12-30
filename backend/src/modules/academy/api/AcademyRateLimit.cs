using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace MyBackend.Modules.Academy.Api;

public static class AcademyRateLimit
{
    public const string CertificatePolicy = "academy-certificate";
    public const string CertificatePdfPolicy = "academy-certificate-pdf";

    public static IServiceCollection AddAcademyRateLimiting(this IServiceCollection services, int certificatePermitLimit)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            foreach (var policy in new[] { CertificatePolicy, CertificatePdfPolicy })
            {
                options.AddPolicy(policy, context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = Math.Max(1, certificatePermitLimit),
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));
            }
        });
        return services;
    }
}
