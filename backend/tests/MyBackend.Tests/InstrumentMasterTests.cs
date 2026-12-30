using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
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
using MyBackend.Modules.StrategiesScanners;
using MyBackend.Modules.StrategiesScanners.Api.Admin;
using MyBackend.Modules.StrategiesScanners.Contracts;
using MyBackend.Modules.StrategiesScanners.Infrastructure;
using MyBackend.Shared;
using MyBackend.Shared.Security;
using Xunit;

namespace MyBackend.Tests;

public sealed class InstrumentMasterTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private IConfiguration _config = null!;

    public async Task InitializeAsync()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "TradingClub",
            ["Jwt:Audience"] = "TradingClubWeb",
            ["Jwt:Key"] = "TEST_ONLY_SECRET_KEY_32_CHARS_MINIMUM_123456",
        };
        _config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings);
        var dbName = "instrument-tests-" + Guid.NewGuid();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        builder.Services.AddPlatformShared(_config);
        builder.Services.AddStrategiesScannersModule();

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseMiddleware<AuthMiddleware>();
        _app.UseAuthorization();
        _app.MapStrategiesScannersModule();

        await _app.StartAsync();

        using (var scope = _app.Services.CreateScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<InstrumentSeedService>();
            await seeder.SeedAsync();
        }

        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Resolution_HandlesAliases_Suffixes_BrokerOverrides_AndUnknownSymbols()
    {
        using var scope = _app.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IInstrumentCatalog>();

        var canonical = await catalog.ResolveAsync("EURUSD", "mt5");
        Assert.NotNull(canonical);
        Assert.Equal("EURUSD", canonical!.Instrument.CanonicalSymbol);
        Assert.Equal("canonical", canonical.MatchKind);

        var miniSuffix = await catalog.ResolveAsync("XAUUSDm", "mt5", "Exness-Trial");
        Assert.NotNull(miniSuffix);
        Assert.Equal("XAUUSD", miniSuffix!.Instrument.CanonicalSymbol);
        Assert.Equal("suffix_stripped", miniSuffix.MatchKind);

        var dotMiniSuffix = await catalog.ResolveAsync("XAUUSD.m", "mt5", "Exness-Trial");
        Assert.NotNull(dotMiniSuffix);
        Assert.Equal("XAUUSD", dotMiniSuffix!.Instrument.CanonicalSymbol);
        Assert.Equal("suffix_stripped", dotMiniSuffix.MatchKind);

        var dotSuffix = await catalog.ResolveAsync("EURUSD.raw", "mt5", "ICMarkets-Demo");
        Assert.NotNull(dotSuffix);
        Assert.Equal("EURUSD", dotSuffix!.Instrument.CanonicalSymbol);
        Assert.Equal("suffix_stripped", dotSuffix.MatchKind);

        var alias = await catalog.ResolveAsync("GOLD", "mt5");
        Assert.NotNull(alias);
        Assert.Equal("XAUUSD", alias!.Instrument.CanonicalSymbol);
        Assert.Equal("alias_global", alias.MatchKind);

        var cryptoAlias = await catalog.ResolveAsync("BTC/USD", "tradingview");
        Assert.NotNull(cryptoAlias);
        Assert.Equal("BTCUSD", cryptoAlias!.Instrument.CanonicalSymbol);

        var unknown = await catalog.ResolveAsync("FAKECOIN999", "mt5");
        Assert.Null(unknown);

        var tvSym = await catalog.ToExternalSymbolAsync(canonical.Instrument.Id, "tradingview");
        Assert.Equal("FX:EURUSD", tvSym);
    }

    [Fact]
    public async Task AdminCrud_MappingOverride_CacheInvalidation_AndAuthBoundaries_Work()
    {
        // Unauthenticated -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/strategies-scanners/instruments")).StatusCode);

        // Customer cannot call admin endpoints -> 403
        using var custAdminReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/instruments");
        AddToken(custAdminReq, "cust-1", UserRoles.Customer, UserAudiences.Customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(custAdminReq)).StatusCode);

        // Admin cannot call customer endpoint -> 403
        using var adminCustReq = new HttpRequestMessage(HttpMethod.Get, "/api/strategies-scanners/instruments");
        AddToken(adminCustReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(adminCustReq)).StatusCode);

        // Admin creates US30 instrument -> 201 Created
        var createPayload = new UpsertInstrumentRequest(
            "US30",
            "Dow Jones Industrial Average",
            "index",
            "USD",
            "USD",
            1,
            0.1m,
            1m,
            0.01m,
            50m,
            0.01m,
            "TVC:DJI");
        using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/admin/instruments")
        {
            Content = JsonContent.Create(createPayload),
        };
        AddToken(createReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        var createResp = await _client.SendAsync(createReq);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        using var createdDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        var createdId = createdDoc.RootElement.GetProperty("id").GetGuid();

        // Duplicate canonical symbol -> 409 Conflict
        using var dupReq = new HttpRequestMessage(HttpMethod.Post, "/api/admin/instruments")
        {
            Content = JsonContent.Create(createPayload),
        };
        AddToken(dupReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(dupReq)).StatusCode);

        // Add broker-scoped symbol mapping "WS30.CASH" on "Pepperstone-Demo"
        using var mapReq = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/instruments/{createdId}/mappings")
        {
            Content = JsonContent.Create(new CreateSymbolMappingRequest("mt5", "Pepperstone-Demo", "WS30.cash", 10)),
        };
        AddToken(mapReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        var mapResp = await _client.SendAsync(mapReq);
        Assert.Equal(HttpStatusCode.Created, mapResp.StatusCode);

        // Customer immediately resolves the newly mapped broker symbol (verifies cache invalidation)
        using var resolveReq = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/strategies-scanners/instruments/resolve?symbol=WS30.cash&sourceSystem=mt5&brokerServer=Pepperstone-Demo");
        AddToken(resolveReq, "cust-1", UserRoles.Customer, UserAudiences.Customer);
        var resolveResp = await _client.SendAsync(resolveReq);
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);

        using var resolveDoc = JsonDocument.Parse(await resolveResp.Content.ReadAsStringAsync());
        Assert.Equal("US30", resolveDoc.RootElement.GetProperty("instrument").GetProperty("canonicalSymbol").GetString());
        Assert.Equal("exact_broker", resolveDoc.RootElement.GetProperty("matchKind").GetString());

        // Invalid sourceSystem -> 400 on both customer resolve and admin test-resolve
        using var badSourceReq = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/strategies-scanners/instruments/resolve?symbol=EURUSD&sourceSystem=bogus");
        AddToken(badSourceReq, "cust-1", UserRoles.Customer, UserAudiences.Customer);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badSourceReq)).StatusCode);

        using var badAdminSourceReq = new HttpRequestMessage(HttpMethod.Post, "/api/admin/instruments/test-resolve")
        {
            Content = JsonContent.Create(new TestResolveRequest("EURUSD", "bogus")),
        };
        AddToken(badAdminSourceReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badAdminSourceReq)).StatusCode);

        // Overlong TradingView symbol -> 400 (not Postgres 500)
        using var badTvReq = new HttpRequestMessage(HttpMethod.Post, "/api/admin/instruments")
        {
            Content = JsonContent.Create(createPayload with
            {
                CanonicalSymbol = "NAS100",
                TradingViewSymbol = new string('X', 65),
            }),
        };
        AddToken(badTvReq, "adm-1", UserRoles.Admin, UserAudiences.Admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badTvReq)).StatusCode);

        // Customer listing filters by assetClass
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/strategies-scanners/instruments?assetClass=index");
        AddToken(listReq, "cust-1", UserRoles.Customer, UserAudiences.Customer);
        var listResp = await _client.SendAsync(listReq);
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
        Assert.Single(listDoc.RootElement.EnumerateArray());
    }

    private void AddToken(HttpRequestMessage request, string id, string role, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, id),
                new Claim(ClaimTypes.Name, "Test User"),
                new Claim(ClaimTypes.Role, role),
                new Claim("audience", audience),
            ],
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds);

        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));
    }
}
