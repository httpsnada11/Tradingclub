using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Brokers.Api.Customer;
using MyBackend.Modules.Brokers.Application;
using MyBackend.Modules.Brokers.Infrastructure;
using MyBackend.Modules.Journal.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class BrokerConnectionsTests
{
    [Fact]
    public async Task CreateListGetRotateDisconnectDelete_HappyPath_AndNeverExposesRawKey()
    {
        await using var db = CreateDb();
        var service = new BrokerConnectionService(new EfBrokerConnectionStore(db), TimeProvider.System);
        var userId = "user-a";
        const string secret1 = "super-secret-key-12345";
        const string secret2 = "rotated-secret-key-67890";

        var created = await service.CreateAsync(
            userId,
            new CreateBrokerConnectionRequest(" MT5 ", "TradeQuo", "TradeQuo-Server", "12345678", "LIVE", secret1),
            CancellationToken.None);

        Assert.Equal(BrokerServiceStatus.Ok, created.Status);
        var dto = created.Value!;
        Assert.Equal("mt5", dto.Platform);
        Assert.Equal("live", dto.AccountMode);
        Assert.True(dto.HasCredentialKey);
        Assert.Equal("active", dto.Status);

        // Raw key is NEVER stored directly
        var raw = await db.Set<ConnectedAccountRecord>().SingleAsync(a => a.Id == dto.Id);
        var originalHash = raw.KeyHash;
        Assert.NotNull(originalHash);
        Assert.NotEqual(secret1, originalHash);

        // List & Get
        Assert.Single(await service.ListAsync(userId, CancellationToken.None));
        Assert.NotNull(await service.GetAsync(userId, dto.Id, CancellationToken.None));

        // Rotate key
        var rotated = await service.RotateKeyAsync(userId, dto.Id, new RotateBrokerKeyRequest(secret2), CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Ok, rotated.Status);
        Assert.True(rotated.Value!.HasCredentialKey);
        var afterRotate = await db.Set<ConnectedAccountRecord>().AsNoTracking().SingleAsync(a => a.Id == dto.Id);
        Assert.NotEqual(originalHash, afterRotate.KeyHash);
        Assert.NotEqual(secret2, afterRotate.KeyHash);

        // Disconnect clears keyHash and marks disconnected
        var disc = await service.DisconnectAsync(userId, dto.Id, CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Ok, disc.Status);
        Assert.Equal("disconnected", disc.Value!.Status);
        Assert.False(disc.Value.HasCredentialKey);

        // Delete succeeds when no trades are linked
        var del = await service.DeleteAsync(userId, dto.Id, CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Ok, del.Status);
        Assert.Null(await service.GetAsync(userId, dto.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DuplicateAccount_OrKey_ReturnsConflict()
    {
        await using var db = CreateDb();
        var service = new BrokerConnectionService(new EfBrokerConnectionStore(db), TimeProvider.System);

        var first = await service.CreateAsync(
            "user-a",
            new CreateBrokerConnectionRequest("mt5", "TradeQuo", "Server-1", "10001", "demo", "unique-secret-key-111"),
            CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Ok, first.Status);

        var dupAccount = await service.CreateAsync(
            "user-b",
            new CreateBrokerConnectionRequest("mt5", "TradeQuo", "Server-1", "10001", "demo", "other-secret-key-222"),
            CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Conflict, dupAccount.Status);

        var dupKey = await service.CreateAsync(
            "user-b",
            new CreateBrokerConnectionRequest("mt5", "TradeQuo", "Server-1", "10002", "demo", "unique-secret-key-111"),
            CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Conflict, dupKey.Status);
    }

    [Fact]
    public async Task OwnershipIsolation_AndValidation_WorkCorrectly()
    {
        await using var db = CreateDb();
        var service = new BrokerConnectionService(new EfBrokerConnectionStore(db), TimeProvider.System);

        var bad = await service.CreateAsync(
            "user-a",
            new CreateBrokerConnectionRequest("", "", "", "", "paper", "short"),
            CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.ValidationFailed, bad.Status);
        Assert.Contains("platform", bad.Errors!.Keys);
        Assert.Contains("accountMode", bad.Errors.Keys);
        Assert.Contains("credentialKey", bad.Errors.Keys);

        var created = (await service.CreateAsync(
            "user-a",
            new CreateBrokerConnectionRequest("mt5", "TradeQuo", "Server-1", "55555", "live"),
            CancellationToken.None)).Value!;

        Assert.Null(await service.GetAsync("user-b", created.Id, CancellationToken.None));
        Assert.Empty(await service.ListAsync("user-b", CancellationToken.None));
        Assert.Equal(BrokerServiceStatus.NotFound, (await service.RotateKeyAsync("user-b", created.Id, new RotateBrokerKeyRequest("another-valid-secret"), CancellationToken.None)).Status);
        Assert.Equal(BrokerServiceStatus.NotFound, (await service.DisconnectAsync("user-b", created.Id, CancellationToken.None)).Status);
        Assert.Equal(BrokerServiceStatus.NotFound, (await service.DeleteAsync("user-b", created.Id, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Delete_WithExistingTrades_ReturnsConflict()
    {
        await using var db = CreateDb();
        var service = new BrokerConnectionService(new EfBrokerConnectionStore(db), TimeProvider.System);
        var now = DateTime.UtcNow;

        var created = (await service.CreateAsync(
            "user-a",
            new CreateBrokerConnectionRequest("mt5", "TradeQuo", "Server-1", "77777", "live"),
            CancellationToken.None)).Value!;

        db.Set<TradeRecord>().Add(new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = "user-a",
            ConnectedAccountId = created.Id,
            Platform = "mt5",
            Source = "bridge_sync",
            Symbol = "XAUUSD",
            Direction = "buy",
            Volume = 1m,
            OpenedAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var del = await service.DeleteAsync("user-a", created.Id, CancellationToken.None);
        Assert.Equal(BrokerServiceStatus.Conflict, del.Status);
        Assert.NotNull(await service.GetAsync("user-a", created.Id, CancellationToken.None));
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"brokers-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }
}
