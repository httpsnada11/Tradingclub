using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.News.Application;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Infrastructure;

public sealed class EfNewsStore : INewsStore
{
    private readonly IDbContextFactory<AppDbContext> _factory;

    public EfNewsStore(IDbContextFactory<AppDbContext> factory)
    {
        _factory = factory;
    }

    public async Task UpsertSourceAsync(NewsSource source, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var handle = source.Handle.Trim().ToLowerInvariant();
        var existing = await db.Set<NewsSource>()
            .FirstOrDefaultAsync(item => item.Handle == handle, cancellationToken);

        if (existing is null)
        {
            source.Handle = handle;
            db.Set<NewsSource>().Add(source);
        }
        else
        {
            existing.Name = source.Name;
            existing.AvatarUrl = source.AvatarUrl ?? existing.AvatarUrl;
            existing.Enabled = true;
            source.Id = existing.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NewsSource>> GetEnabledSourcesAsync(CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsSource>()
            .AsNoTracking()
            .Where(source => source.Enabled)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByUrlHashAsync(string urlHash, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .AnyAsync(item => item.UrlHash == urlHash, cancellationToken);
    }

    public async Task<bool> ExistsByExternalIdAsync(string externalId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(externalId)) return false;
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .AnyAsync(item => item.ExternalId == externalId, cancellationToken);
    }

    public async Task AddItemAsync(NewsItem item, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var source = await db.Set<NewsSource>().FirstOrDefaultAsync(source => source.Id == item.SourceId, cancellationToken);
        if (source is null)
        {
            throw new InvalidOperationException("News source does not exist.");
        }

        item.SourceId = source.Id;
        db.Set<NewsItem>().Add(item);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NewsItem>> GetRecentBySourceHandleAsync(
        string handle,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var normalized = handle.Trim().ToLowerInvariant();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .Include(item => item.Source)
            .Where(item => item.Source!.Handle == normalized)
            .OrderByDescending(item => item.PublishedAtUtc)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);
    }

    public async Task SetImageUrlAsync(Guid itemId, string imageUrl, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var item = await db.Set<NewsItem>().FindAsync([itemId], cancellationToken);
        if (item is null)
        {
            return;
        }

        item.ImageUrl = imageUrl;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<NewsItem?> GetItemAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .Include(item => item.Source)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public async Task<NewsItemPage> GetFeedAsync(NewsPageQuery query, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var q = db.Set<NewsItem>().AsNoTracking().Include(item => item.Source).AsQueryable();
        q = ApplyFilters(db, q, query.Category, query.Query);

        if (NewsCursor.TryDecode(query.Cursor, out var pivot, out var lastId))
        {
            q = q.Where(item => item.PublishedAtUtc < pivot || (item.PublishedAtUtc == pivot && item.Id.CompareTo(lastId) < 0));
        }

        var items = await q
            .OrderByDescending(item => item.PublishedAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);

        return ToPage(items, query.Limit);
    }

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .Select(item => item.Category)
            .Where(category => category != null && category != "")
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountNewerThanAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        return await db.Set<NewsItem>()
            .AsNoTracking()
            .CountAsync(item => item.PublishedAtUtc > sinceUtc, cancellationToken);
    }

    public async Task<NewsItemPage> GetSavedAsync(
        string userId,
        string? cursor,
        int limit,
        string lang,
        string? queryText,
        CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var q = db.Set<SavedNewsItem>()
            .AsNoTracking()
            .Where(saved => saved.UserId == userId)
            .Include(saved => saved.NewsItem)!.ThenInclude(item => item!.Source)
            .Select(saved => new { saved.SavedAtUtc, Item = saved.NewsItem! });

        if (!string.IsNullOrWhiteSpace(queryText))
        {
            var term = queryText.Trim();
            var upper = term.ToUpperInvariant();
            if (db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                var pattern = $"%{EscapeLike(term)}%";
                q = q.Where(row => EF.Functions.ILike(row.Item.TitleEn, pattern)
                    || (row.Item.TitleEs != null && EF.Functions.ILike(row.Item.TitleEs, pattern))
                    || row.Item.Tickers.Contains(upper));
            }
            else
            {
                var lower = term.ToLowerInvariant();
                q = q.Where(row => row.Item.TitleEn.ToLower().Contains(lower)
                    || (row.Item.TitleEs != null && row.Item.TitleEs.ToLower().Contains(lower))
                    || row.Item.Tickers.Contains(upper));
            }
        }

        if (NewsCursor.TryDecode(cursor, out var pivot, out var lastId))
        {
            q = q.Where(row => row.Item.PublishedAtUtc < pivot || (row.Item.PublishedAtUtc == pivot && row.Item.Id.CompareTo(lastId) < 0));
        }

        var rows = await q
            .OrderByDescending(row => row.Item.PublishedAtUtc)
            .ThenByDescending(row => row.Item.Id)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        return ToPage(rows.Select(row => row.Item).ToList(), limit);
    }

    public async Task<bool> SaveAsync(
        string userId,
        Guid newsItemId,
        DateTimeOffset savedAtUtc,
        CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var exists = await db.Set<SavedNewsItem>()
            .AnyAsync(saved => saved.UserId == userId && saved.NewsItemId == newsItemId, cancellationToken);
        if (exists) return false;

        db.Set<SavedNewsItem>().Add(new SavedNewsItem
        {
            UserId = userId,
            NewsItemId = newsItemId,
            SavedAtUtc = savedAtUtc
        });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UnsaveAsync(string userId, Guid newsItemId, CancellationToken cancellationToken)
    {
        await using var db = _factory.CreateDbContext();
        var existing = await db.Set<SavedNewsItem>()
            .FirstOrDefaultAsync(saved => saved.UserId == userId && saved.NewsItemId == newsItemId, cancellationToken);
        if (existing is null) return false;

        db.Set<SavedNewsItem>().Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<HashSet<Guid>> GetSavedIdsAsync(
        string userId,
        IEnumerable<Guid> itemIds,
        CancellationToken cancellationToken)
    {
        var ids = itemIds.Distinct().ToArray();
        if (ids.Length == 0) return new HashSet<Guid>();

        await using var db = _factory.CreateDbContext();
        var saved = await db.Set<SavedNewsItem>()
            .AsNoTracking()
            .Where(saved => saved.UserId == userId && ids.Contains(saved.NewsItemId))
            .Select(saved => saved.NewsItemId)
            .ToListAsync(cancellationToken);
        return saved.ToHashSet();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static IQueryable<NewsItem> ApplyFilters(
        AppDbContext db,
        IQueryable<NewsItem> q,
        string? category,
        string? query)
    {
        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            q = q.Where(item => item.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            var upper = term.ToUpperInvariant();
            if (db.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                var pattern = $"%{EscapeLike(term)}%";
                q = q.Where(item => EF.Functions.ILike(item.TitleEn, pattern)
                    || (item.TitleEs != null && EF.Functions.ILike(item.TitleEs, pattern))
                    || item.Tickers.Contains(upper));
            }
            else
            {
                var lower = term.ToLowerInvariant();
                q = q.Where(item => item.TitleEn.ToLower().Contains(lower)
                    || (item.TitleEs != null && item.TitleEs.ToLower().Contains(lower))
                    || item.Tickers.Contains(upper));
            }
        }

        return q;
    }

    private static NewsItemPage ToPage(List<NewsItem> items, int limit)
    {
        string? next = null;
        if (items.Count > limit)
        {
            var last = items[limit - 1];
            next = NewsCursor.Encode(last.PublishedAtUtc, last.Id);
            items = items.Take(limit).ToList();
        }
        return new NewsItemPage(items, next);
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
