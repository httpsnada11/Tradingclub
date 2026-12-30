using Microsoft.EntityFrameworkCore;
using Npgsql;
using MyBackend.Data;
using MyBackend.Modules.Brokers.Domain;
using MyBackend.Modules.Journal.Infrastructure;

namespace MyBackend.Modules.Brokers.Infrastructure;

public sealed class EfBrokerConnectionStore(AppDbContext db) : IBrokerConnectionStore
{
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public async Task<IReadOnlyList<BrokerConnectionModel>> ListAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var rows = await db.Set<ConnectedAccountRecord>()
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task<BrokerConnectionModel?> GetAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var row = await db.Set<ConnectedAccountRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken);

        return row is null ? null : Map(row);
    }

    public async Task<BrokerConnectionMutationResult> CreateAsync(
        string userId,
        CreateBrokerConnectionCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var exists = await db.Set<ConnectedAccountRecord>()
            .AsNoTracking()
            .AnyAsync(
                a => a.Platform == command.Platform
                     && a.Server == command.Server
                     && a.ExternalAccountId == command.ExternalAccountId,
                cancellationToken);

        if (exists)
        {
            return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Duplicate);
        }

        if (command.KeyHash is not null)
        {
            var keyExists = await db.Set<ConnectedAccountRecord>()
                .AsNoTracking()
                .AnyAsync(a => a.KeyHash == command.KeyHash, cancellationToken);
            if (keyExists)
            {
                return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Duplicate);
            }
        }

        var record = new ConnectedAccountRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Platform = command.Platform,
            Broker = command.Broker,
            Server = command.Server,
            ExternalAccountId = command.ExternalAccountId,
            AccountMode = command.AccountMode,
            KeyHash = command.KeyHash,
            Status = "active",
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        db.Set<ConnectedAccountRecord>().Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Duplicate);
        }

        return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Ok, Map(record));
    }

    public async Task<BrokerConnectionMutationResult> RotateKeyAsync(
        string userId,
        Guid id,
        string keyHash,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<ConnectedAccountRecord>()
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken);

        if (record is null)
        {
            return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.NotFound);
        }

        var keyExists = await db.Set<ConnectedAccountRecord>()
            .AsNoTracking()
            .AnyAsync(a => a.Id != id && a.KeyHash == keyHash, cancellationToken);
        if (keyExists)
        {
            return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Duplicate);
        }

        record.KeyHash = keyHash;
        record.UpdatedAtUtc = nowUtc;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Duplicate);
        }

        return new BrokerConnectionMutationResult(BrokerConnectionMutationStatus.Ok, Map(record));
    }

    public async Task<BrokerConnectionModel?> DisconnectAsync(
        string userId,
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<ConnectedAccountRecord>()
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken);

        if (record is null)
        {
            return null;
        }

        record.Status = "disconnected";
        record.KeyHash = null;
        record.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(cancellationToken);
        return Map(record);
    }

    public async Task<BrokerConnectionMutationStatus> DeleteAsync(
        string userId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<ConnectedAccountRecord>()
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken);

        if (record is null)
        {
            return BrokerConnectionMutationStatus.NotFound;
        }

        var hasTrades = await db.Set<TradeRecord>()
            .AsNoTracking()
            .AnyAsync(t => t.ConnectedAccountId == id, cancellationToken);

        if (hasTrades)
        {
            return BrokerConnectionMutationStatus.HasLinkedTrades;
        }

        db.Set<ConnectedAccountRecord>().Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return BrokerConnectionMutationStatus.Ok;
    }

    private static BrokerConnectionModel Map(ConnectedAccountRecord a) => new(
        a.Id,
        a.UserId,
        a.Platform,
        a.Broker,
        a.Server,
        a.ExternalAccountId,
        a.AccountMode,
        !string.IsNullOrEmpty(a.KeyHash),
        a.Status,
        a.LastSyncAtUtc,
        a.CreatedAtUtc,
        a.UpdatedAtUtc);
}
