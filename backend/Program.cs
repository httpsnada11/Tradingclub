using MyBackend.Modules.Dashboard;
using MyBackend.Shared;
using MyBackend.Shared.Modules;
using MyBackend.Shared.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddPlatformShared();

builder.Services.AddDashboardModule();

builder.Services.AddSingleton(new ModuleRegistry(new[]
{
    DashboardModule.Manifest,
}));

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
