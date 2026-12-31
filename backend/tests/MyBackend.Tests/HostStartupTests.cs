using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyBackend.Data;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Dashboard.Application;
using MyBackend.Modules.News.Application;
using Xunit;

namespace MyBackend.Tests;

[Collection("HostProcessEnv")]
public sealed class HostStartupTests
{
    [Fact]
    public void Real_host_refuses_to_start_in_production_with_mock_providers()
    {
        var environmentVariables = new Dictionary<string, string?>
        {
            ["Calendar__Provider"] = "Mock",
            ["News__Provider"] = "Mock",
            ["ConnectionStrings__DefaultConnection"] =
                "Host=localhost;Database=startup-guard;Username=test;Password=test",
            ["Calendar__Ingest__ApiKey"] = "test-calendar-key",
            ["News__Finnhub__ApiKey"] = "test-finnhub-key",
            ["Jwt__Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["SeedAdmin__Password"] = "NotTheDefaultPassword!42"
        };
        var originalEnvironmentVariables = environmentVariables.ToDictionary(
            entry => entry.Key,
            entry => Environment.GetEnvironmentVariable(entry.Key));

        try
        {
            foreach (var entry in environmentVariables)
            {
                Environment.SetEnvironmentVariable(entry.Key, entry.Value);
            }

            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

            var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

            Assert.Contains("Calendar:Provider", exception.ToString());
            Assert.Contains("News:Provider", exception.ToString());
        }
        finally
        {
            foreach (var entry in originalEnvironmentVariables)
            {
                Environment.SetEnvironmentVariable(entry.Key, entry.Value);
            }
        }
    }

    [Fact]
    public void Real_host_builds_with_validated_dependencies_and_resolves_module_services()
    {
        var databaseName = "host-startup-tests-" + Guid.NewGuid();
        var environmentVariables = new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["DOTNET_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__DefaultConnection"] =
                $"Host=localhost;Database={databaseName};Username=test;Password=test",
            ["Calendar__Provider"] = "Mock",
            ["News__Provider"] = "Mock"
        };
        var originalEnvironmentVariables = environmentVariables.ToDictionary(
            entry => entry.Key,
            entry => Environment.GetEnvironmentVariable(entry.Key));

        try
        {
            foreach (var entry in environmentVariables)
            {
                Environment.SetEnvironmentVariable(entry.Key, entry.Value);
            }

            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Testing");
                    builder.ConfigureAppConfiguration((_, configuration) =>
                    {
                        configuration.AddInMemoryCollection(environmentVariables);
                    });
                    builder.ConfigureTestServices(services =>
                    {
                        services.RemoveAll<DbContextOptions<AppDbContext>>();
                        services.RemoveAll<IDbContextFactory<AppDbContext>>();
                        services.RemoveAll<AppDbContext>();
                        services.AddDbContextFactory<AppDbContext>(
                            options => options.UseInMemoryDatabase(databaseName),
                            ServiceLifetime.Singleton);
                        services.AddScoped<AppDbContext>(provider =>
                            provider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

                        foreach (var descriptor in services
                                     .Where(descriptor => descriptor.ImplementationType?.Name == "NewsSyncHostedService")
                                     .ToList())
                        {
                            services.Remove(descriptor);
                        }
                    });
                });

            using var client = factory.CreateClient();
            using var scope = factory.Services.CreateScope();

            var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
            var newsService = scope.ServiceProvider.GetRequiredService<INewsService>();
            var calendarStore = scope.ServiceProvider.GetRequiredService<ICalendarEventStore>();
            var dashboardService = scope.ServiceProvider.GetRequiredService<IDashboardService>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.Equal("Testing", environment.EnvironmentName);
            Assert.NotNull(newsService);
            Assert.NotNull(calendarStore);
            Assert.NotNull(dashboardService);
            Assert.NotNull(dbContext);
        }
        finally
        {
            foreach (var entry in originalEnvironmentVariables)
            {
                Environment.SetEnvironmentVariable(entry.Key, entry.Value);
            }
        }
    }
}
