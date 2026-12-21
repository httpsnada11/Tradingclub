using Microsoft.Extensions.Hosting;

namespace MyBackend.Startup;

public static class SeedAdminPolicy
{
    public static bool ShouldSeed(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !environment.IsEnvironment("Testing") && !environment.IsProduction();
    }
}
