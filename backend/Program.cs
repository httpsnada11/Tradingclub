using MyBackend.Modules;
using MyBackend.Modules.AiAgent;
using MyBackend.Modules.Broker;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Calendar.Api.Ingest;
using MyBackend.Modules.Dashboard;
using MyBackend.Shared;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using MyBackend.Data;
using MyBackend.Auth;
using MyBackend.Models;

var builder = WebApplication.CreateBuilder(args);

var conn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(conn));
builder.Services.AddOpenApi();
builder.Services.AddPlatformShared(builder.Configuration);

builder.Services.AddCalendarModule(builder.Configuration);
builder.Services.AddDashboardModule();
builder.Services.AddBrokerModule();
builder.Services.AddAiAgentModule(builder.Configuration);

builder.Services.AddSingleton(new ModuleRegistry(
    new[] { DashboardModule.Manifest, CalendarModule.Manifest, AiAgentModule.Manifest }
        .Concat(ScaffoldModuleCatalog.Manifests)));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<AuthMiddleware>();
app.UseMiddleware<CalendarIngestPreflightMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithTags("System");

app.MapModuleCatalog();
app.MapDashboardModule();
app.MapBrokerModule();
app.MapCalendarModule();
app.MapAiAgentModule();
app.MapAuthEndpoints();

var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthorizationPolicies.AdminOnly);
admin.MapGet("/overview", () => Results.Ok(new { status = "ok", area = "admin" }));

app.Run();

public partial class Program;
