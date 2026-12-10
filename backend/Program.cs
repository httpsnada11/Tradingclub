using MyBackend.Modules;
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Dashboard;
using MyBackend.Shared;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;
using Microsoft.EntityFrameworkCore;
using MyBackend.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddOpenApi();
builder.Services.AddPlatformShared();

builder.Services.AddCalendarModule();
builder.Services.AddDashboardModule();

builder.Services.AddSingleton(new ModuleRegistry(
    new[] { DashboardModule.Manifest, CalendarModule.Manifest }
        .Concat(ScaffoldModuleCatalog.Manifests)));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseMiddleware<AuthMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithTags("System");

app.MapModuleCatalog();
app.MapDashboardModule();

app.Run();

public partial class Program;
