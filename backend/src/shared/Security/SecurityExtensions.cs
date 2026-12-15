namespace MyBackend.Shared.Security;

public static class SecurityExtensions
{
    public static IServiceCollection AddSharedSecurity(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
        services.AddAudienceAuthorization(config);
        return services;
    }
}
