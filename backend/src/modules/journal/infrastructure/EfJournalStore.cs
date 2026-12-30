using Microsoft.EntityFrameworkCore;
using Npgsql;
using MyBackend.Data;
using MyBackend.Modules.Journal.Domain;

namespace MyBackend.Modules.Journal.Infrastructure;

public sealed class EfJournalStore(AppDbContext db) : IJournalStore, IJournalEntryStore, IJournalEntryTradeStore, IJournalNoteStore, IJournalTagStore, IJournalAttachmentStore, IJournalPerformanceStore
{
    public const string ManualValue = "manual";
    public const int MaxAttachmentsPerEntry = 10;

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private async Task<JournalEntryRecord?> LockEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        if (db.Database.IsNpgsql())
        {
            return await db.Set<JournalEntryRecord>()
                .FromSql($"SELECT * FROM journal_entries WHERE id = {entryId} AND user_id = {userId} FOR UPDATE")
                .FirstOrDefaultAsync(cancellationToken);
        }

        return await db.Set<JournalEntryRecord>()
            .FirstOrDefaultAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<TradeModel>> ListTradesAsync(
        string userId,
        TradeListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Set<TradeRecord>()
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.DeletedAtUtc == null);

        if (!string.IsNullOrWhiteSpace(filter.Symbol))
        {
            var sym = filter.Symbol.Trim().ToUpperInvariant();
            query = query.Where(t => t.Symbol == sym);
        }

        if (!string.IsNullOrWhiteSpace(filter.Direction))
        {
            var dir = filter.Direction.Trim().ToLowerInvariant();
            query = query.Where(t => t.Direction == dir);
        }

        if (!string.IsNullOrWhiteSpace(filter.Source))
        {
            var src = filter.Source.Trim().ToLowerInvariant();
            query = query.Where(t => t.Source == src);
        }

        var rows = await query
            .OrderByDescending(t => t.OpenedAtUtc)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Skip(Math.Max(0, filter.Offset))
            .Take(Math.Clamp(filter.Limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task<TradeModel?> GetTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var row = await db.Set<TradeRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tradeId && t.UserId == userId && t.DeletedAtUtc == null, cancellationToken);

        return row is null ? null : Map(row);
    }

    public async Task<TradeModel> CreateManualTradeAsync(
        string userId,
        ManualTradeCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = new TradeRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ConnectedAccountId = null,
            Platform = ManualValue,
            Source = ManualValue,
            ExternalTradeId = null,
            Symbol = command.Symbol,
            Direction = command.Direction,
            Volume = command.Volume,
            OpenPrice = command.OpenPrice,
            ClosePrice = command.ClosePrice,
            OpenedAtUtc = EnsureUtc(command.OpenedAtUtc),
            ClosedAtUtc = command.ClosedAtUtc.HasValue ? EnsureUtc(command.ClosedAtUtc.Value) : null,
            RealizedPnl = command.RealizedPnl,
            Commission = command.Commission,
            Swap = command.Swap,
            Currency = command.Currency,
            SchemaVersion = 1,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        db.Set<TradeRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return Map(record);
    }

    public async Task<TradeMutationResult> UpdateManualTradeAsync(
        string userId,
        Guid tradeId,
        ManualTradeCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<TradeRecord>()
            .FirstOrDefaultAsync(t => t.Id == tradeId && t.UserId == userId && t.DeletedAtUtc == null, cancellationToken);

        if (record is null)
        {
            return new TradeMutationResult(TradeMutationStatus.NotFound);
        }

        if (!string.Equals(record.Source, ManualValue, StringComparison.OrdinalIgnoreCase))
        {
            return new TradeMutationResult(TradeMutationStatus.NotManual);
        }

        record.Symbol = command.Symbol;
        record.Direction = command.Direction;
        record.Volume = command.Volume;
        record.OpenPrice = command.OpenPrice;
        record.ClosePrice = command.ClosePrice;
        record.OpenedAtUtc = EnsureUtc(command.OpenedAtUtc);
        record.ClosedAtUtc = command.ClosedAtUtc.HasValue ? EnsureUtc(command.ClosedAtUtc.Value) : null;
        record.RealizedPnl = command.RealizedPnl;
        record.Commission = command.Commission;
        record.Swap = command.Swap;
        record.Currency = command.Currency;
        record.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(cancellationToken);
        return new TradeMutationResult(TradeMutationStatus.Updated, Map(record));
    }

    public async Task<TradeDeleteResult> SoftDeleteManualTradeAsync(
        string userId,
        Guid tradeId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<TradeRecord>()
            .FirstOrDefaultAsync(t => t.Id == tradeId && t.UserId == userId && t.DeletedAtUtc == null, cancellationToken);

        if (record is null)
        {
            return TradeDeleteResult.NotFound;
        }

        if (!string.Equals(record.Source, ManualValue, StringComparison.OrdinalIgnoreCase))
        {
            return TradeDeleteResult.NotManual;
        }

        record.DeletedAtUtc = nowUtc;
        record.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(cancellationToken);
        return TradeDeleteResult.Deleted;
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static TradeModel Map(TradeRecord t) => new(
        t.Id,
        t.UserId,
        t.ConnectedAccountId,
        t.Platform,
        t.Source,
        t.ExternalTradeId,
        t.Symbol,
        t.Direction,
        t.Volume,
        t.OpenPrice,
        t.ClosePrice,
        t.OpenedAtUtc,
        t.ClosedAtUtc,
        t.RealizedPnl,
        t.Commission,
        t.Swap,
        t.Currency,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);

    public async Task<IReadOnlyList<JournalEntryModel>> ListEntriesAsync(
        string userId,
        JournalEntryListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .Where(e => e.UserId == userId);

        if (!string.IsNullOrWhiteSpace(filter.EntryKind))
        {
            var kind = filter.EntryKind.Trim().ToLowerInvariant();
            query = query.Where(e => e.EntryKind == kind);
        }

        var rows = await query
            .OrderByDescending(e => e.CreatedAtUtc)
            .ThenByDescending(e => e.Id)
            .Skip(Math.Max(0, filter.Offset))
            .Take(Math.Clamp(filter.Limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(MapEntry).ToList();
    }

    public async Task<JournalEntryModel?> GetEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var row = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        return row is null ? null : MapEntry(row);
    }

    public async Task<JournalEntryModel> CreateEntryAsync(
        string userId,
        JournalEntryCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = new JournalEntryRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EntryKind = command.EntryKind,
            Title = command.Title,
            ReviewPeriod = command.ReviewPeriod,
            PeriodStartUtc = command.PeriodStartUtc.HasValue ? EnsureUtc(command.PeriodStartUtc.Value) : null,
            PeriodEndUtc = command.PeriodEndUtc.HasValue ? EnsureUtc(command.PeriodEndUtc.Value) : null,
            Rating = command.Rating,
            Summary = command.Summary,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        db.Set<JournalEntryRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return MapEntry(record);
    }

    public async Task<EntryUpdateResult> UpdateEntryWithResultAsync(
        string userId,
        Guid entryId,
        JournalEntryCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var tx = db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var record = await LockEntryAsync(userId, entryId, cancellationToken);
        if (record is null)
        {
            return new EntryUpdateResult(EntryUpdateStatus.NotFound);
        }

        if (string.Equals(command.EntryKind, "trade", StringComparison.OrdinalIgnoreCase))
        {
            var linkCount = await db.Set<JournalEntryTradeRecord>()
                .AsNoTracking()
                .CountAsync(l => l.JournalEntryId == entryId, cancellationToken);
            if (linkCount > 1)
            {
                return new EntryUpdateResult(EntryUpdateStatus.TooManyLinkedTrades);
            }
        }

        record.EntryKind = command.EntryKind;
        record.Title = command.Title;
        record.ReviewPeriod = command.ReviewPeriod;
        record.PeriodStartUtc = command.PeriodStartUtc.HasValue ? EnsureUtc(command.PeriodStartUtc.Value) : null;
        record.PeriodEndUtc = command.PeriodEndUtc.HasValue ? EnsureUtc(command.PeriodEndUtc.Value) : null;
        record.Rating = command.Rating;
        record.Summary = command.Summary;
        record.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null)
        {
            await tx.CommitAsync(cancellationToken);
        }

        return new EntryUpdateResult(EntryUpdateStatus.Updated, MapEntry(record));
    }

    public async Task<bool> DeleteEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalEntryRecord>()
            .FirstOrDefaultAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (record is null)
        {
            return false;
        }

        db.Set<JournalEntryRecord>().Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static JournalEntryModel MapEntry(JournalEntryRecord e) => new(
        e.Id,
        e.UserId,
        e.EntryKind,
        e.Title,
        e.ReviewPeriod,
        e.PeriodStartUtc,
        e.PeriodEndUtc,
        e.Rating,
        e.Summary,
        e.CreatedAtUtc,
        e.UpdatedAtUtc);

    public async Task<IReadOnlyList<TradeModel>?> ListLinkedTradesAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return null;
        }

        var rows = await db.Set<JournalEntryTradeRecord>()
            .AsNoTracking()
            .Where(l => l.JournalEntryId == entryId)
            .Join(
                db.Set<TradeRecord>().AsNoTracking().Where(t => t.UserId == userId && t.DeletedAtUtc == null),
                l => l.TradeId,
                t => t.Id,
                (l, t) => new { Link = l, Trade = t })
            .OrderByDescending(x => x.Trade.OpenedAtUtc)
            .ThenByDescending(x => x.Link.CreatedAtUtc)
            .Select(x => x.Trade)
            .ToListAsync(cancellationToken);

        return rows.Select(Map).ToList();
    }

    public async Task<LinkTradeResult> LinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var tx = db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var entry = await LockEntryAsync(userId, entryId, cancellationToken);
        if (entry is null)
        {
            return new LinkTradeResult(LinkTradeStatus.NotFound);
        }

        var trade = await db.Set<TradeRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tradeId && t.UserId == userId && t.DeletedAtUtc == null, cancellationToken);

        if (trade is null)
        {
            return new LinkTradeResult(LinkTradeStatus.NotFound);
        }

        var existingTradeIds = await db.Set<JournalEntryTradeRecord>()
            .AsNoTracking()
            .Where(l => l.JournalEntryId == entryId)
            .Select(l => l.TradeId)
            .ToListAsync(cancellationToken);

        if (existingTradeIds.Contains(tradeId))
        {
            return new LinkTradeResult(LinkTradeStatus.AlreadyLinked);
        }

        if (string.Equals(entry.EntryKind, "trade", StringComparison.OrdinalIgnoreCase) && existingTradeIds.Count >= 1)
        {
            return new LinkTradeResult(LinkTradeStatus.LimitExceeded);
        }

        var link = new JournalEntryTradeRecord
        {
            JournalEntryId = entryId,
            TradeId = tradeId,
            CreatedAtUtc = nowUtc
        };

        db.Set<JournalEntryTradeRecord>().Add(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new LinkTradeResult(LinkTradeStatus.AlreadyLinked);
        }

        return new LinkTradeResult(LinkTradeStatus.Linked, Map(trade));
    }

    public async Task<ReplaceLinksResult> ReplaceEntryTradesAsync(
        string userId,
        Guid entryId,
        IReadOnlyList<Guid> tradeIds,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var distinctIds = tradeIds.Distinct().ToList();

        await using var tx = db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var entry = await LockEntryAsync(userId, entryId, cancellationToken);
        if (entry is null)
        {
            return new ReplaceLinksResult(ReplaceLinksStatus.NotFound);
        }

        if (string.Equals(entry.EntryKind, "trade", StringComparison.OrdinalIgnoreCase) && distinctIds.Count > 1)
        {
            return new ReplaceLinksResult(ReplaceLinksStatus.LimitExceeded);
        }

        var existingLinks = await db.Set<JournalEntryTradeRecord>()
            .Where(l => l.JournalEntryId == entryId)
            .ToListAsync(cancellationToken);

        var existingIdSet = existingLinks.Select(l => l.TradeId).ToHashSet();
        var newlyAddedIds = distinctIds.Where(id => !existingIdSet.Contains(id)).ToList();

        if (newlyAddedIds.Count > 0)
        {
            var validNewCount = await db.Set<TradeRecord>()
                .AsNoTracking()
                .CountAsync(t => newlyAddedIds.Contains(t.Id) && t.UserId == userId && t.DeletedAtUtc == null, cancellationToken);

            if (validNewCount != newlyAddedIds.Count)
            {
                return new ReplaceLinksResult(ReplaceLinksStatus.InvalidTrade);
            }
        }

        var desiredSet = distinctIds.ToHashSet();
        var toRemove = existingLinks.Where(l => !desiredSet.Contains(l.TradeId)).ToList();
        var changed = toRemove.Count > 0 || newlyAddedIds.Count > 0;
        if (toRemove.Count > 0)
        {
            db.Set<JournalEntryTradeRecord>().RemoveRange(toRemove);
        }

        foreach (var newId in newlyAddedIds)
        {
            db.Set<JournalEntryTradeRecord>().Add(new JournalEntryTradeRecord
            {
                JournalEntryId = entryId,
                TradeId = newId,
                CreatedAtUtc = nowUtc
            });
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new ReplaceLinksResult(ReplaceLinksStatus.InvalidTrade);
        }

        var activeTrades = await db.Set<JournalEntryTradeRecord>()
            .AsNoTracking()
            .Where(l => l.JournalEntryId == entryId)
            .Join(
                db.Set<TradeRecord>().AsNoTracking().Where(t => t.UserId == userId && t.DeletedAtUtc == null),
                l => l.TradeId,
                t => t.Id,
                (l, t) => new { Link = l, Trade = t })
            .OrderByDescending(x => x.Trade.OpenedAtUtc)
            .ThenByDescending(x => x.Link.CreatedAtUtc)
            .Select(x => x.Trade)
            .ToListAsync(cancellationToken);

        return new ReplaceLinksResult(ReplaceLinksStatus.Replaced, activeTrades.Select(Map).ToList(), changed);
    }

    public async Task<bool> UnlinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return false;
        }

        var link = await db.Set<JournalEntryTradeRecord>()
            .FirstOrDefaultAsync(l => l.JournalEntryId == entryId && l.TradeId == tradeId, cancellationToken);

        if (link is null)
        {
            return false;
        }

        db.Set<JournalEntryTradeRecord>().Remove(link);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<JournalNoteModel>?> ListNotesAsync(
        string userId,
        Guid entryId,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return null;
        }

        var rows = await db.Set<JournalNoteRecord>()
            .AsNoTracking()
            .Where(n => n.JournalEntryId == entryId && n.UserId == userId)
            .OrderBy(n => n.CreatedAtUtc)
            .ThenBy(n => n.Id)
            .Skip(Math.Max(0, offset))
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(MapNote).ToList();
    }

    public async Task<JournalNoteModel?> GetNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken)
    {
        var row = await db.Set<JournalNoteRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == noteId && n.JournalEntryId == entryId && n.UserId == userId, cancellationToken);

        return row is null ? null : MapNote(row);
    }

    public async Task<JournalNoteModel?> CreateNoteAsync(
        string userId,
        Guid entryId,
        string body,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return null;
        }

        var record = new JournalNoteRecord
        {
            Id = Guid.NewGuid(),
            JournalEntryId = entryId,
            UserId = userId,
            Body = body,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        db.Set<JournalNoteRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return MapNote(record);
    }

    public async Task<JournalNoteModel?> UpdateNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        string body,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalNoteRecord>()
            .FirstOrDefaultAsync(n => n.Id == noteId && n.JournalEntryId == entryId && n.UserId == userId, cancellationToken);

        if (record is null)
        {
            return null;
        }

        record.Body = body;
        record.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(cancellationToken);
        return MapNote(record);
    }

    public async Task<bool> DeleteNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalNoteRecord>()
            .FirstOrDefaultAsync(n => n.Id == noteId && n.JournalEntryId == entryId && n.UserId == userId, cancellationToken);

        if (record is null)
        {
            return false;
        }

        db.Set<JournalNoteRecord>().Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static JournalNoteModel MapNote(JournalNoteRecord n) => new(
        n.Id,
        n.JournalEntryId,
        n.UserId,
        n.Body,
        n.CreatedAtUtc,
        n.UpdatedAtUtc);

    public async Task<IReadOnlyList<JournalTagModel>> ListTagsAsync(
        string userId,
        string? kind,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var query = db.Set<JournalTagRecord>()
            .AsNoTracking()
            .Where(t => t.UserId == userId);

        if (!string.IsNullOrWhiteSpace(kind))
        {
            var normalizedKind = kind.Trim().ToLowerInvariant();
            query = query.Where(t => t.Kind == normalizedKind);
        }

        var rows = await query
            .OrderBy(t => t.Kind)
            .ThenBy(t => t.NormalizedName)
            .Skip(Math.Max(0, offset))
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(MapTag).ToList();
    }

    public async Task<TagMutationResult> CreateTagAsync(
        string userId,
        JournalTagCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var exists = await db.Set<JournalTagRecord>()
            .AsNoTracking()
            .AnyAsync(t => t.UserId == userId && t.Kind == command.Kind && t.NormalizedName == command.NormalizedName, cancellationToken);

        if (exists)
        {
            return new TagMutationResult(TagMutationStatus.Duplicate);
        }

        var record = new JournalTagRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = command.Name,
            NormalizedName = command.NormalizedName,
            Kind = command.Kind,
            Color = command.Color,
            CreatedAtUtc = nowUtc
        };

        db.Set<JournalTagRecord>().Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new TagMutationResult(TagMutationStatus.Duplicate);
        }

        return new TagMutationResult(TagMutationStatus.Ok, MapTag(record));
    }

    public async Task<TagMutationResult> UpdateTagAsync(
        string userId,
        Guid tagId,
        JournalTagCommand command,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalTagRecord>()
            .FirstOrDefaultAsync(t => t.Id == tagId && t.UserId == userId, cancellationToken);

        if (record is null)
        {
            return new TagMutationResult(TagMutationStatus.NotFound);
        }

        var duplicate = await db.Set<JournalTagRecord>()
            .AsNoTracking()
            .AnyAsync(t => t.Id != tagId && t.UserId == userId && t.Kind == command.Kind && t.NormalizedName == command.NormalizedName, cancellationToken);

        if (duplicate)
        {
            return new TagMutationResult(TagMutationStatus.Duplicate);
        }

        record.Name = command.Name;
        record.NormalizedName = command.NormalizedName;
        record.Kind = command.Kind;
        record.Color = command.Color;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new TagMutationResult(TagMutationStatus.Duplicate);
        }

        return new TagMutationResult(TagMutationStatus.Ok, MapTag(record));
    }

    public async Task<bool> DeleteTagAsync(
        string userId,
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalTagRecord>()
            .FirstOrDefaultAsync(t => t.Id == tagId && t.UserId == userId, cancellationToken);

        if (record is null)
        {
            return false;
        }

        db.Set<JournalTagRecord>().Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<JournalTagModel>?> ListEntryTagsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return null;
        }

        var rows = await db.Set<JournalEntryTagRecord>()
            .AsNoTracking()
            .Where(l => l.JournalEntryId == entryId)
            .Join(
                db.Set<JournalTagRecord>().AsNoTracking().Where(t => t.UserId == userId),
                l => l.TagId,
                t => t.Id,
                (l, t) => t)
            .OrderBy(t => t.Kind)
            .ThenBy(t => t.NormalizedName)
            .ToListAsync(cancellationToken);

        return rows.Select(MapTag).ToList();
    }

    public async Task<AssignTagResult> AssignTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return new AssignTagResult(AssignTagStatus.NotFound);
        }

        var tag = await db.Set<JournalTagRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tagId && t.UserId == userId, cancellationToken);

        if (tag is null)
        {
            return new AssignTagResult(AssignTagStatus.NotFound);
        }

        var alreadyAssigned = await db.Set<JournalEntryTagRecord>()
            .AsNoTracking()
            .AnyAsync(l => l.JournalEntryId == entryId && l.TagId == tagId, cancellationToken);

        if (alreadyAssigned)
        {
            return new AssignTagResult(AssignTagStatus.AlreadyAssigned);
        }

        db.Set<JournalEntryTagRecord>().Add(new JournalEntryTagRecord
        {
            JournalEntryId = entryId,
            TagId = tagId,
            CreatedAtUtc = nowUtc
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return new AssignTagResult(AssignTagStatus.AlreadyAssigned);
        }

        return new AssignTagResult(AssignTagStatus.Assigned, MapTag(tag));
    }

    public async Task<bool> RemoveTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return false;
        }

        var link = await db.Set<JournalEntryTagRecord>()
            .FirstOrDefaultAsync(l => l.JournalEntryId == entryId && l.TagId == tagId, cancellationToken);

        if (link is null)
        {
            return false;
        }

        db.Set<JournalEntryTagRecord>().Remove(link);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static JournalTagModel MapTag(JournalTagRecord t) => new(
        t.Id,
        t.UserId,
        t.Name,
        t.NormalizedName,
        t.Kind,
        t.Color,
        t.CreatedAtUtc);

    public async Task<IReadOnlyList<JournalAttachmentMetadataModel>?> ListAttachmentsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var entryExists = await db.Set<JournalEntryRecord>()
            .AsNoTracking()
            .AnyAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);

        if (!entryExists)
        {
            return null;
        }

        // Project metadata only so bytea content is never loaded for listings.
        return await db.Set<JournalAttachmentRecord>()
            .AsNoTracking()
            .Where(a => a.JournalEntryId == entryId && a.UserId == userId)
            .OrderBy(a => a.CreatedAtUtc)
            .ThenBy(a => a.Id)
            .Select(a => new JournalAttachmentMetadataModel(
                a.Id,
                a.JournalEntryId,
                a.UserId,
                a.FileName,
                a.ContentType,
                a.SizeBytes,
                a.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<JournalAttachmentContentModel?> GetAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var row = await db.Set<JournalAttachmentRecord>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.Id == attachmentId && a.JournalEntryId == entryId && a.UserId == userId,
                cancellationToken);

        return row is null
            ? null
            : new JournalAttachmentContentModel(
                row.Id,
                row.JournalEntryId,
                row.UserId,
                row.FileName,
                row.ContentType,
                row.SizeBytes,
                row.Content,
                row.CreatedAtUtc);
    }

    public async Task<AttachmentCreateResult> CreateAttachmentAsync(
        string userId,
        Guid entryId,
        JournalAttachmentUploadCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        await using var tx = db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var entry = await LockEntryAsync(userId, entryId, cancellationToken);
        if (entry is null)
        {
            return new AttachmentCreateResult(AttachmentCreateStatus.NotFound);
        }

        var count = await db.Set<JournalAttachmentRecord>()
            .AsNoTracking()
            .CountAsync(a => a.JournalEntryId == entryId && a.UserId == userId, cancellationToken);

        if (count >= MaxAttachmentsPerEntry)
        {
            return new AttachmentCreateResult(AttachmentCreateStatus.LimitExceeded);
        }

        var record = new JournalAttachmentRecord
        {
            Id = Guid.NewGuid(),
            JournalEntryId = entryId,
            UserId = userId,
            FileName = command.FileName,
            ContentType = command.ContentType,
            SizeBytes = command.Content.Length,
            Content = command.Content,
            CreatedAtUtc = nowUtc
        };

        db.Set<JournalAttachmentRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        if (tx is not null)
        {
            await tx.CommitAsync(cancellationToken);
        }

        return new AttachmentCreateResult(
            AttachmentCreateStatus.Created,
            new JournalAttachmentMetadataModel(
                record.Id,
                record.JournalEntryId,
                record.UserId,
                record.FileName,
                record.ContentType,
                record.SizeBytes,
                record.CreatedAtUtc));
    }

    public async Task<bool> DeleteAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<JournalAttachmentRecord>()
            .FirstOrDefaultAsync(
                a => a.Id == attachmentId && a.JournalEntryId == entryId && a.UserId == userId,
                cancellationToken);

        if (record is null)
        {
            return false;
        }

        db.Set<JournalAttachmentRecord>().Remove(record);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<int> CountOpenTradesAsync(
        string userId,
        CancellationToken cancellationToken) =>
        db.Set<TradeRecord>()
            .AsNoTracking()
            .CountAsync(t => t.UserId == userId && t.DeletedAtUtc == null && t.ClosedAtUtc == null, cancellationToken);

    public async Task<IReadOnlyList<PerformanceAggregateRow>> GetCurrencyAggregatesAsync(
        string userId,
        PerformanceFilter filter,
        CancellationToken cancellationToken)
    {
        var query = BuildClosedPerformanceQuery(userId, filter)
            .Select(t => new
            {
                Currency = t.Currency == null || t.Currency == "" ? "UNSPECIFIED" : t.Currency.ToUpper(),
                HasPnl = t.RealizedPnl != null,
                NetPnl = (t.RealizedPnl ?? 0m) + (t.Commission ?? 0m) + (t.Swap ?? 0m)
            });

        var rows = await query
            .GroupBy(t => t.Currency)
            .Select(g => new
            {
                Currency = g.Key,
                ClosedCount = g.Count(),
                ScoredTrades = g.Sum(t => t.HasPnl ? 1 : 0),
                UnscoredTrades = g.Sum(t => t.HasPnl ? 0 : 1),
                WinningTrades = g.Sum(t => t.HasPnl && t.NetPnl > 0m ? 1 : 0),
                LosingTrades = g.Sum(t => t.HasPnl && t.NetPnl < 0m ? 1 : 0),
                BreakevenTrades = g.Sum(t => t.HasPnl && t.NetPnl == 0m ? 1 : 0),
                TotalWinPnl = g.Sum(t => t.HasPnl && t.NetPnl > 0m ? t.NetPnl : 0m),
                TotalLossPnl = g.Sum(t => t.HasPnl && t.NetPnl < 0m ? t.NetPnl : 0m),
                TotalNetPnl = g.Sum(t => t.HasPnl ? t.NetPnl : 0m)
            })
            .OrderBy(r => r.Currency)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PerformanceAggregateRow(
                string.Empty,
                r.Currency,
                r.ClosedCount,
                r.ScoredTrades,
                r.UnscoredTrades,
                r.WinningTrades,
                r.LosingTrades,
                r.BreakevenTrades,
                r.TotalWinPnl,
                r.TotalLossPnl,
                r.TotalNetPnl))
            .ToList();
    }

    public async Task<IReadOnlyList<PerformanceAggregateRow>> GetSymbolAggregatesAsync(
        string userId,
        PerformanceFilter filter,
        CancellationToken cancellationToken)
    {
        var query = BuildClosedPerformanceQuery(userId, filter)
            .Select(t => new
            {
                t.Symbol,
                Currency = t.Currency == null || t.Currency == "" ? "UNSPECIFIED" : t.Currency.ToUpper(),
                HasPnl = t.RealizedPnl != null,
                NetPnl = (t.RealizedPnl ?? 0m) + (t.Commission ?? 0m) + (t.Swap ?? 0m)
            });

        var rows = await query
            .GroupBy(t => new { t.Symbol, t.Currency })
            .Select(g => new
            {
                g.Key.Symbol,
                g.Key.Currency,
                ClosedCount = g.Count(),
                ScoredTrades = g.Sum(t => t.HasPnl ? 1 : 0),
                UnscoredTrades = g.Sum(t => t.HasPnl ? 0 : 1),
                WinningTrades = g.Sum(t => t.HasPnl && t.NetPnl > 0m ? 1 : 0),
                LosingTrades = g.Sum(t => t.HasPnl && t.NetPnl < 0m ? 1 : 0),
                BreakevenTrades = g.Sum(t => t.HasPnl && t.NetPnl == 0m ? 1 : 0),
                TotalWinPnl = g.Sum(t => t.HasPnl && t.NetPnl > 0m ? t.NetPnl : 0m),
                TotalLossPnl = g.Sum(t => t.HasPnl && t.NetPnl < 0m ? t.NetPnl : 0m),
                TotalNetPnl = g.Sum(t => t.HasPnl ? t.NetPnl : 0m)
            })
            .OrderByDescending(r => r.ClosedCount)
            .ThenBy(r => r.Symbol)
            .ThenBy(r => r.Currency)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PerformanceAggregateRow(
                r.Symbol,
                r.Currency,
                r.ClosedCount,
                r.ScoredTrades,
                r.UnscoredTrades,
                r.WinningTrades,
                r.LosingTrades,
                r.BreakevenTrades,
                r.TotalWinPnl,
                r.TotalLossPnl,
                r.TotalNetPnl))
            .ToList();
    }

    private IQueryable<TradeRecord> BuildClosedPerformanceQuery(string userId, PerformanceFilter filter)
    {
        var query = db.Set<TradeRecord>()
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.DeletedAtUtc == null && t.ClosedAtUtc != null);

        if (filter.FromUtc.HasValue)
        {
            var from = EnsureUtc(filter.FromUtc.Value);
            query = query.Where(t => t.ClosedAtUtc >= from);
        }

        if (filter.ToUtc.HasValue)
        {
            var to = EnsureUtc(filter.ToUtc.Value);
            query = query.Where(t => t.ClosedAtUtc <= to);
        }

        if (!string.IsNullOrWhiteSpace(filter.Symbol))
        {
            var sym = filter.Symbol.Trim().ToUpperInvariant();
            query = query.Where(t => t.Symbol == sym);
        }

        if (!string.IsNullOrWhiteSpace(filter.Source))
        {
            var src = filter.Source.Trim().ToLowerInvariant();
            query = query.Where(t => t.Source == src);
        }

        if (!string.IsNullOrWhiteSpace(filter.Currency))
        {
            var cur = filter.Currency.Trim().ToUpperInvariant();
            query = cur == "UNSPECIFIED"
                ? query.Where(t => t.Currency == null || t.Currency == "")
                : query.Where(t => t.Currency != null && t.Currency.ToUpper() == cur);
        }

        return query;
    }
}
