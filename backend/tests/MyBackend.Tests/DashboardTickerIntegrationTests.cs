using System.IdentityModel.Tokens.Jwt;
using System.Net;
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
using MyBackend.Modules.Calendar;
using MyBackend.Modules.Calendar.Application;
using MyBackend.Modules.Calendar.Domain;
using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Modules.Dashboard;
using MyBackend.Modules.News;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Contracts;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class DashboardTickerIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = "dashboard-ticker-tests-" + Guid.NewGuid();
    private readonly TickerFailureState _failure = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _configuration = null!;
    private DateTimeOffset _now;

    public async Task InitializeAsync()
    {
        _now = DateTimeOffset.UtcNow;
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
            ["Calendar:Provider"] = CalendarOptions.MetaQuotesProvider,
            ["News:Provider"] = "Mock",
        };
        _configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        builder.Services.AddPlatformShared(_configuration);
        builder.Services.AddCalendarModule(_configuration);
        builder.Services.AddNewsModule(_configuration);
        builder.Services.AddDashboardModule();
        foreach (var descriptor in builder.Services
                     .Where(descriptor => descriptor.ImplementationType?.Name == "NewsSyncHostedService")
                     .ToList())
        {
            builder.Services.Remove(descriptor);
        }

        builder.Services.AddSingleton(_failure);
        builder.Services.AddScoped<INewsQuery>(services =>
            new ControllableNewsQuery(services.GetRequiredService<INewsService>(), _failure));

        _app = builder.Build();
        _app.UseRouting();
        _app.UseRateLimiter();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapDashboardModule();

        await _app.StartAsync();
        _client = _app.GetTestClient();
        await SeedAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Ticker_handles_many_parallel_requests_with_real_ef_stores()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => GetTickerAsync()));

        Assert.All(responses, response =>
        {
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.True(response.NewsAvailable);
            Assert.True(response.CalendarAvailable);
            Assert.True(response.News > 0);
            Assert.True(response.Calendar > 0);
        });
    }

    [Fact]
    public async Task Ticker_returns_calendar_rows_when_news_query_throws()
    {
        _failure.NewsThrows = true;
        try
        {
            var response = await GetTickerAsync();

            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.False(response.NewsAvailable);
            Assert.Equal(0, response.News);
            Assert.True(response.CalendarAvailable);
            Assert.True(response.Calendar > 0);
        }
        finally
        {
            _failure.NewsThrows = false;
        }
    }

    [Fact]
    public async Task Calendar_store_range_query_filters_in_storage_and_keeps_order()
    {
        using var scope = _app.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ICalendarEventStore>();

        var rows = await store.GetRangeAsync(
            _now,
            _now.AddDays(1),
            EconomicImpact.High,
            "USD",
            CancellationToken.None);

        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            Assert.True(row.StartsAtUtc >= _now && row.StartsAtUtc <= _now.AddDays(1));
            Assert.Equal(EconomicImpact.High, row.Impact);
            Assert.Equal("USD", row.Currency);
        });
        Assert.Equal(rows.OrderBy(row => row.StartsAtUtc).ThenBy(row => row.SourceEventId), rows);
        Assert.DoesNotContain(rows, row => row.SourceEventId == 9001);
    }

    private async Task<TickerResult> GetTickerAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/ticker");
        AddToken(request);
        var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        return new TickerResult(
            response.StatusCode,
            root.GetProperty("newsAvailable").GetBoolean(),
            root.GetProperty("calendarAvailable").GetBoolean(),
            root.GetProperty("news").GetArrayLength(),
            root.GetProperty("calendar").GetArrayLength());
    }

    private async Task SeedAsync()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        var sourceId = Guid.NewGuid();
        db.Set<NewsSource>().Add(new NewsSource
        {
            Id = sourceId,
            Name = "Integration Wire",
            Handle = "integration-wire",
            Enabled = true
        });
        db.Set<NewsItem>().Add(new NewsItem
        {
            Id = Guid.NewGuid(),
            SourceId = sourceId,
            TitleEn = "Integration headline",
            Url = $"https://example.com/news/{Guid.NewGuid():N}",
            PublishedAtUtc = _now.AddMinutes(-2),
            Category = "general",
            Tickers = new[] { "BTC" },
            UrlHash = Guid.NewGuid().ToString("N")
        });

        db.Set<CalendarEventRecord>().AddRange(
            NewCalendarEvent(1001, 1, _now.AddHours(1), "USD", EconomicImpact.High),
            NewCalendarEvent(1002, 1, _now.AddHours(2), "USD", EconomicImpact.High),
            NewCalendarEvent(1003, 1, _now.AddHours(3), "EUR", EconomicImpact.High),
            NewCalendarEvent(9001, 1, _now.AddDays(60), "USD", EconomicImpact.High));

        await db.SaveChangesAsync();
    }

    private static CalendarEventRecord NewCalendarEvent(
        long eventId,
        long valueId,
        DateTimeOffset startsAtUtc,
        string currency,
        EconomicImpact impact)
        => new()
        {
            SourceEventId = eventId,
            SourceValueId = valueId,
            StartsAtUtc = startsAtUtc.UtcDateTime,
            Country = currency,
            Currency = currency,
            TitleEn = $"{currency} event {eventId}",
            Impact = impact,
            UpdatedAtUtc = DateTime.UtcNow
        };

    private void AddToken(HttpRequestMessage request)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, "ticker-test"),
                new Claim(ClaimTypes.NameIdentifier, "ticker-test"),
                new Claim(ClaimTypes.Name, "Ticker Tester"),
                new Claim(ClaimTypes.Role, UserRoles.Customer),
                new Claim("audience", UserAudiences.Customer)
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));
    }

    private sealed record TickerResult(
        HttpStatusCode Status,
        bool NewsAvailable,
        bool CalendarAvailable,
        int News,
        int Calendar);

    private sealed class TickerFailureState
    {
        public bool NewsThrows { get; set; }
    }

    private sealed class ControllableNewsQuery(INewsService inner, TickerFailureState failure) : INewsQuery
    {
        public async Task<IReadOnlyList<NewsHeadlineSummary>> LatestHeadlinesAsync(
            int count,
            CancellationToken cancellationToken)
        {
            if (failure.NewsThrows)
            {
                throw new InvalidOperationException("News query failed.");
            }

            var page = await inner.GetFeedAsync(
                new NewsPageQuery(null, null, null, count, "en"),
                userId: null,
                cancellationToken);
            return page.Items
                .Select(item => new NewsHeadlineSummary(
                    item.Title,
                    item.SourceName,
                    item.Url,
                    item.PublishedAtUtc))
                .ToList();
        }
    }
}
