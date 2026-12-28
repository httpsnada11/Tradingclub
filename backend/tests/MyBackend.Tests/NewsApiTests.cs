using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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

public sealed class NewsApiTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _config = null!;
    private IServiceProvider _services = null!;
    private string _dbName = null!;

    public async Task InitializeAsync()
    {
        _dbName = "news-tests-" + Guid.NewGuid();
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["News:Provider"] = "Mock",
            ["News:ShowImages"] = "true",
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddNewsModule(builder.Configuration);
        foreach (var d in builder.Services.Where(d => d.ImplementationType?.Name == "NewsSyncHostedService").ToList())
            builder.Services.Remove(d);

        _app = builder.Build();
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
        }
        _app.UseRouting();
        _app.UseRateLimiter();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapNewsModule();

        await _app.StartAsync();
        _client = _app.GetTestClient();
        _services = _app.Services;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        var response = await _client.GetAsync("/api/news/items");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Non_customer_token_returns_403()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/items");
        AddToken(req, "admin-1", "Admin", UserRoles.Admin, UserAudiences.Admin);
        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Items_returns_cursor_paged_newest_first_without_duplicates_or_gaps()
    {
        await SeedAsync(60);
        var all = new List<JsonElement>();
        string? cursor = null;
        for (int i = 0; i < 10; i++)
        {
            var url = "/api/news/items?limit=7" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            AddCustomerToken(req);
            var res = await _client.SendAsync(req);
            res.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var items = doc.RootElement.GetProperty("items").EnumerateArray().Select(e => e.Clone()).ToList();
            all.AddRange(items);
            cursor = doc.RootElement.GetProperty("nextCursor").GetString();
            if (cursor is null) break;
        }

        Assert.Equal(60, all.Count);
        Assert.Equal(60, all.Select(x => x.GetProperty("id").GetString()).Distinct().Count());
        var times = all.Select(x => DateTimeOffset.Parse(x.GetProperty("publishedAtUtc").GetString()!)).ToList();
        var sorted = times.OrderByDescending(x => x).ToList();
        Assert.Equal(sorted, times);
    }

    [Fact]
    public async Task Category_and_query_filters_work_and_query_length_validated()
    {
        await SeedAsync(10);
        using (var bad = new HttpRequestMessage(HttpMethod.Get, "/api/news/items?q=" + new string('a', 81)))
        {
            AddCustomerToken(bad);
            var badRes = await _client.SendAsync(bad);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/items?category=crypto&q=BTC&limit=50");
        AddCustomerToken(req);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, item =>
        {
            Assert.Equal("crypto", item.GetProperty("category").GetString());
            var title = (item.GetProperty("titleEn").GetString() ?? "") + " " + (item.GetProperty("titleEs").GetString() ?? "");
            var tickers = item.GetProperty("tickers").EnumerateArray().Select(t => t.GetString()).ToList();
            Assert.True(title.Contains("BTC", StringComparison.OrdinalIgnoreCase) || tickers.Contains("BTC"));
        });
    }

    [Fact]
    public async Task Es_falls_back_to_english_when_title_missing()
    {
        await SeedAsync(1, withSpanish: false);
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/items?lang=es");
        AddCustomerToken(req);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var item = doc.RootElement.GetProperty("items").EnumerateArray().First();
        Assert.Equal(item.GetProperty("titleEn").GetString(), item.GetProperty("title").GetString());
        Assert.True(item.GetProperty("titleEs").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task Save_unsave_are_idempotent_and_scoped_to_user()
    {
        var ids = await SeedAsync(2);
        var id = ids[0];

        using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/news/saved/{id}"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NoContent, res.StatusCode); }
        using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/news/saved/{id}"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NoContent, res.StatusCode); }

        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/saved"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); res.EnsureSuccessStatusCode();
          using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
          var items = doc.RootElement.GetProperty("items").EnumerateArray().ToList();
          Assert.Single(items); Assert.Equal(id.ToString(), items[0].GetProperty("id").GetString()); }

        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/saved"))
        { AddToken(req, "user-b", "B", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); res.EnsureSuccessStatusCode();
          using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
          Assert.Empty(doc.RootElement.GetProperty("items").EnumerateArray()); }

        using (var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/news/saved/{id}"))
        { AddToken(req, "user-b", "B", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NoContent, res.StatusCode); }

        // B cannot delete A's save - A still has it
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/saved"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); res.EnsureSuccessStatusCode();
          using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
          Assert.Single(doc.RootElement.GetProperty("items").EnumerateArray()); }

        using (var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/news/saved/{id}"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NoContent, res.StatusCode); }
        using (var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/news/saved/{id}"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NoContent, res.StatusCode); }

        using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/news/saved/{Guid.NewGuid()}"))
        { AddToken(req, "user-a", "A", UserRoles.Customer, UserAudiences.Customer); var res = await _client.SendAsync(req); Assert.Equal(HttpStatusCode.NotFound, res.StatusCode); }
    }

    [Fact]
    public async Task Ticker_search_matches_ticker_not_title()
    {
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var source = new NewsSource { Id = Guid.NewGuid(), Name = "S", Handle = "s", Enabled = true };
            db.Set<NewsSource>().Add(source);
            var url = "https://example.com/ticker-only";
            db.Set<NewsItem>().Add(new NewsItem
            {
                Id = Guid.NewGuid(), SourceId = source.Id,
                TitleEn = "No coin name here", TitleEs = null,
                Url = url, ImageUrl = null, PublishedAtUtc = DateTimeOffset.UtcNow,
                Category = "crypto", Tickers = new[] { "BTC", "ETH" }, UrlHash = NewsUrl.CanonicalHash(url)
            });
            await db.SaveChangesAsync();
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/items?q=BTC&limit=50");
        AddCustomerToken(req);
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, i => i.GetProperty("tickers").EnumerateArray().Any(t => t.GetString() == "BTC"));
        Assert.DoesNotContain(items, i => (i.GetProperty("titleEn").GetString() ?? "").Contains("BTC"));
    }

    [Fact]
    public async Task New_count_and_categories_work()
    {
        await SeedAsync(5);
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var count = await db.Set<NewsItem>().CountAsync();
            Assert.Equal(5, count);
        }
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/news/categories");
        AddCustomerToken(req);
        var res = await _client.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, body);
        using var doc = JsonDocument.Parse(body);
        Assert.NotEmpty(doc.RootElement.EnumerateArray());

        using var req2 = new HttpRequestMessage(HttpMethod.Get, $"/api/news/new-count?since={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddMinutes(-30).ToString("O"))}");
        AddCustomerToken(req2);
        var res2 = await _client.SendAsync(req2);
        res2.EnsureSuccessStatusCode();
        using var doc2 = JsonDocument.Parse(await res2.Content.ReadAsStringAsync());
        Assert.True(doc2.RootElement.GetProperty("count").GetInt32() >= 0);
    }

    private async Task<List<Guid>> SeedAsync(int count, bool withSpanish = true)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var source = new NewsSource { Id = Guid.NewGuid(), Name = "Investing", Handle = "investing", Enabled = true };
        db.Set<NewsSource>().Add(source);
        var ids = new List<Guid>();
        for (int i = 0; i < count; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            var category = i % 3 == 0 ? "forex" : i % 3 == 1 ? "crypto" : "markets";
            var url = $"https://example.com/item-{Guid.NewGuid()}-{i}";
            db.Set<NewsItem>().Add(new NewsItem
            {
                Id = id,
                SourceId = source.Id,
                TitleEn = category == "crypto" ? $"BTC news {i}" : $"Market news {i}",
                TitleEs = withSpanish && i % 2 == 0 ? $"Noticia {i}" : null,
                Url = url,
                ImageUrl = i % 2 == 0 ? "https://images.example.com/a.jpg" : null,
                PublishedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-i),
                Category = category,
                Tickers = category == "crypto" ? new[] { "BTC" } : new[] { "SPX" },
                UrlHash = NewsUrl.CanonicalHash(url)
            });
        }
        await db.SaveChangesAsync();
        var c = await db.Set<NewsItem>().CountAsync();
        if (c != count) throw new Exception($"seeded {c} expected {count}");
        return ids;
    }

    private void AddCustomerToken(HttpRequestMessage request) =>
        AddToken(request, "user-1", "Jordan Avery", UserRoles.Customer, UserAudiences.Customer);

    private void AddToken(HttpRequestMessage request, string id, string name, string role, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, id),
                new Claim(ClaimTypes.NameIdentifier, id),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience)
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);
        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwt);
    }
}
