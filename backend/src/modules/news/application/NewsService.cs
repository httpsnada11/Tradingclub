using MyBackend.Modules.News.Contracts;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Application;

public sealed record NewsItemDto(
    string Id,
    string SourceName,
    string SourceHandle,
    string? SourceAvatarUrl,
    string Title,
    string TitleEn,
    string? TitleEs,
    string? Summary,
    string Url,
    string? ImageUrl,
    DateTimeOffset PublishedAtUtc,
    string Category,
    IReadOnlyList<string> Tickers,
    bool Saved);

public sealed record NewsFeedResponse(IReadOnlyList<NewsItemDto> Items, string? NextCursor);

public interface INewsService
{
    Task<NewsFeedResponse> GetFeedAsync(NewsPageQuery query, string? userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<int> GetNewCountAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
    Task<NewsFeedResponse> GetSavedAsync(string userId, string? cursor, int limit, string lang, string? query, CancellationToken cancellationToken);
    Task<bool> SaveAsync(string userId, Guid itemId, CancellationToken cancellationToken);
    Task<bool> UnsaveAsync(string userId, Guid itemId, CancellationToken cancellationToken);
}

internal sealed class NewsService : INewsService, INewsQuery
{
    private readonly INewsStore _store;
    private readonly TimeProvider _clock;

    public NewsService(INewsStore store, TimeProvider clock)
    {
        _store = store;
        _clock = clock;
    }

    public async Task<NewsFeedResponse> GetFeedAsync(NewsPageQuery query, string? userId, CancellationToken cancellationToken)
    {
        var page = await _store.GetFeedAsync(query, cancellationToken);
        var savedIds = userId is null ? new HashSet<Guid>() : await _store.GetSavedIdsAsync(userId, page.Items.Select(i => i.Id), cancellationToken);
        return ToResponse(page, query.Lang, savedIds);
    }

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        var cats = await _store.GetCategoriesAsync(cancellationToken);
        return cats.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task<int> GetNewCountAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken)
        => _store.CountNewerThanAsync(sinceUtc, cancellationToken);

    public async Task<NewsFeedResponse> GetSavedAsync(string userId, string? cursor, int limit, string lang, string? query, CancellationToken cancellationToken)
    {
        var page = await _store.GetSavedAsync(userId, cursor, limit, lang, query, cancellationToken);
        var savedIds = page.Items.Select(i => i.Id).ToHashSet();
        return ToResponse(page, lang, savedIds);
    }

    public async Task<bool> SaveAsync(string userId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await _store.GetItemAsync(itemId, cancellationToken);
        if (item is null) return false;
        await _store.SaveAsync(userId, itemId, _clock.GetUtcNow(), cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UnsaveAsync(string userId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await _store.GetItemAsync(itemId, cancellationToken);
        if (item is null) return false;
        await _store.UnsaveAsync(userId, itemId, cancellationToken);
        await _store.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<NewsHeadlineSummary>> LatestHeadlinesAsync(int count, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(count, 1, 20);
        var page = await _store.GetFeedAsync(new NewsPageQuery(null, null, null, take, "en"), cancellationToken);
        return page.Items.Select(i => new NewsHeadlineSummary(i.TitleEn, i.Source?.Name ?? "", i.Url, i.PublishedAtUtc)).ToList();
    }

    private static NewsFeedResponse ToResponse(NewsItemPage page, string lang, HashSet<Guid> savedIds)
    {
        var items = page.Items.Select(i => new NewsItemDto(
            i.Id.ToString(),
            i.Source?.Name ?? "",
            i.Source?.Handle ?? "",
            i.Source?.AvatarUrl,
            ResolveTitle(i, lang),
            i.TitleEn,
            i.TitleEs,
            i.Summary,
            i.Url,
            i.ImageUrl,
            i.PublishedAtUtc,
            i.Category,
            i.Tickers,
            savedIds.Contains(i.Id))).ToList();
        return new NewsFeedResponse(items, page.NextCursor);
    }

    internal static string ResolveTitle(NewsItem item, string lang)
    {
        if (string.Equals(lang, "es", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(item.TitleEs))
            return item.TitleEs!;
        return item.TitleEn;
    }
}
