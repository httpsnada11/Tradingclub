using MyBackend.Modules;
using MyBackend.Modules.Academy;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Calendar.Api.Ingest;
using MyBackend.Modules.Dashboard;
using MyBackend.Modules.Events;
using MyBackend.Modules.News;
using MyBackend.Modules.Zoom;
using MyBackend.Shared;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;
using MyBackend.Startup;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using MyBackend.Data;
using MyBackend.Auth;
using MyBackend.Models;

var builder = WebApplication.CreateBuilder(args);

StartupConfigurationGuard.Validate(builder.Configuration, builder.Environment);

var conn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Host.UseDefaultServiceProvider((context, options) =>
{
    var validate = !context.HostingEnvironment.IsProduction();
    options.ValidateScopes = validate;
    options.ValidateOnBuild = validate;
});

void ConfigureDbContext(DbContextOptionsBuilder options) => options.UseNpgsql(conn);

builder.Services.AddDbContextFactory<AppDbContext>(ConfigureDbContext, ServiceLifetime.Singleton);
builder.Services.AddScoped<AppDbContext>(services =>
    services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());
builder.Services.AddOpenApi();
builder.Services.AddPlatformShared(builder.Configuration);

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (allowedOrigins.Length > 0)
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
            .WithExposedHeaders("Content-Range", "Accept-Ranges", "Content-Length");
}));

builder.Services.AddCalendarModule(builder.Configuration);
builder.Services.AddDashboardModule();
builder.Services.AddEventsModule();
builder.Services.AddZoomModule(builder.Configuration);
builder.Services.AddNewsModule(builder.Configuration);
builder.Services.AddAcademyModule(builder.Configuration);

builder.Services.AddSingleton(new ModuleRegistry(
    new[] { DashboardModule.Manifest, CalendarModule.Manifest, EventsModule.Manifest, NewsModule.Manifest, AcademyModule.Manifest }
        .Concat(ScaffoldModuleCatalog.Manifests)));

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (SeedAdminPolicy.ShouldSeed(app.Environment))
    {
        var seedEmail = (app.Configuration["SeedAdmin:Email"] ?? "admin@tradingclub.local").Trim().ToLowerInvariant();
        var seedPassword = app.Configuration["SeedAdmin:Password"] ?? "Admin12345!";
        var seedName = app.Configuration["SeedAdmin:FullName"] ?? "Test Admin";
        if (!await db.Users.AnyAsync(u => u.Email == seedEmail))
        {
            var adminUser = new User
            {
                FullName = seedName,
                Email = seedEmail,
                Role = "admin",
                AuthProvider = AuthProvider.EMAIL,
                IsEmailVerified = true
            };
            adminUser.PasswordHash = new PasswordHasher<User>().HashPassword(adminUser, seedPassword);
            db.Users.Add(adminUser);
            await db.SaveChangesAsync();
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<AuthMiddleware>();
app.UseMiddleware<CalendarIngestPreflightMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithTags("System");

app.MapModuleCatalog();
app.MapDashboardModule();
app.MapCalendarModule();
app.MapEventsModule();
app.MapNewsModule();
app.MapAcademyModule();
app.MapAuthEndpoints();

var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthorizationPolicies.AdminOnly);
admin.MapGet("/overview", () => Results.Ok(new { status = "ok", area = "admin" }));

app.Run();

public partial class Program;
