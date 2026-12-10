namespace MyBackend.Shared.Security;

public static class SecurityExtensions
{
    public static IServiceCollection AddSharedSecurity(this IServiceCollection services)
    {
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
        services.AddAudienceAuthorization();
        return services;
    }
}
