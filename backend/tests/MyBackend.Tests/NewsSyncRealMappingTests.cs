using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using MyBackend.Data;
using MyBackend.Modules.News;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class NewsSyncRealMappingTests
{
    [Fact]
    public async Task Sync_with_mock_provider_persists_and_get_endpoint_returns_items_including_ticker_search()
    {
        var marker = Guid.NewGuid().ToString("N");
        var dbName = "news-sync-tests-" + Guid.NewGuid();
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["News:Provider"] = "Mock"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddPlatformShared(config);
        builder.Services.AddNewsModule(builder.Configuration);
        foreach (var descriptor in builder.Services
                     .Where(descriptor => descriptor.ImplementationType?.Name == "NewsSyncHostedService")
                     .ToList())
        {
            builder.Services.Remove(descriptor);
        }
        builder.Services.AddSingleton(new FixedProvider { Marker = marker });
        builder.Services.AddScoped<INewsProvider>(services => services.GetRequiredService<FixedProvider>());

        var app = builder.Build();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseMiddleware<AuthMiddleware>();
        app.UseAuthorization();
        app.MapNewsModule();

        await using (app)
        {
            await app.StartAsync();
            var client = app.GetTestClient();
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.EnsureCreatedAsync();
            }

            int added;
            using (var scope = app.Services.CreateScope())
            {
                var sync = scope.ServiceProvider.GetRequiredService<INewsSyncService>();
                added = await sync.SyncAsync(CancellationToken.None);
            }
            Assert.True(added >= 2);

            using (var scope = app.Services.CreateScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<INewsStore>();
                var page = await store.GetFeedAsync(
                    new NewsPageQuery(null, "BTC", null, 50, "en"),
                    CancellationToken.None);
                Assert.Contains(page.Items, item => item.TitleEn.Contains(marker) && item.Tickers.Contains("BTC"));

                var byMarker = await store.GetFeedAsync(
                    new NewsPageQuery(null, marker, null, 20, "en"),
                    CancellationToken.None);
                Assert.True(byMarker.Items.Count >= 2);
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/news/items?q=BTC&limit=50");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                CreateCustomerToken(config));
            var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var apiItems = document.RootElement.GetProperty("items").EnumerateArray().ToList();
            Assert.Contains(apiItems, item =>
                item.GetProperty("titleEn").GetString()?.Contains(marker) == true
                && item.GetProperty("tickers").EnumerateArray().Any(ticker => ticker.GetString() == "BTC"));
        }
    }

    private static string CreateCustomerToken(IConfiguration config)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: new[] { new Claim("sub", "news-sync-test"), new Claim("role", "customer") },
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class FixedProvider : INewsProvider
    {
        public string Marker { get; init; } = string.Empty;

        public Task<IReadOnlyList<ExternalNewsItem>> FetchRecentAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<ExternalNewsItem> items = new[]
            {
                new ExternalNewsItem(
                    "TestWire",
                    "testwire",
                    "https://example.com/a.png",
                    $"Marker {Marker} headline",
                    null,
                    "Summary A",
                    $"https://example.com/news/{Marker}/a",
                    null,
                    DateTimeOffset.UtcNow,
                    "crypto",
                    new[] { "BTC", "ETH" },
                    "1"),
                new ExternalNewsItem(
                    "TestWire",
                    "testwire",
                    "https://example.com/a.png",
                    $"Marker {Marker} second",
                    "Segundo",
                    "Summary B",
                    $"https://example.com/news/{Marker}/b",
                    null,
                    DateTimeOffset.UtcNow.AddMinutes(-1),
                    "forex",
                    new[] { "EURUSD" },
                    "2")
            };
            return Task.FromResult(items);
        }
    }
}
