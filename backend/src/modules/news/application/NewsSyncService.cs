using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Domain;
using MyBackend.Modules.News.Domain.Ports;

namespace MyBackend.Modules.News.Application;

public interface INewsSyncService
{
    Task<int> SyncAsync(CancellationToken cancellationToken);
}

public sealed class NewsSyncService : INewsSyncService
{
    private const string CointelegraphHandle = "cointelegraph";

    private readonly INewsProvider _provider;
    private readonly INewsStore _store;
    private readonly ILogger<NewsSyncService> _logger;
    private readonly INewsCoverSource? _coverSource;
    private readonly IOptions<NewsOptions>? _options;

    public NewsSyncService(
        INewsProvider provider,
        INewsStore store,
        ILogger<NewsSyncService> logger,
        INewsCoverSource? coverSource = null,
        IOptions<NewsOptions>? options = null)
    {
        _provider = provider;
        _store = store;
        _logger = logger;
        _coverSource = coverSource;
        _options = options;
    }

    public async Task<int> SyncAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ExternalNewsItem> items;
        try
        {
            items = await _provider.FetchRecentAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "News provider fetch failed.");
            throw;
        }

        _logger.LogInformation("News sync fetched {Count} items from provider.", items.Count);

        var covers = await LoadCoversAsync(cancellationToken);
        var genericPatterns = _options?.Value.Images.GenericPatterns ?? Array.Empty<string>();
        var enrichedIncoming = 0;
        var enrichedStored = await EnrichStoredItemsAsync(covers, genericPatterns, cancellationToken);

        var added = 0;
        var skipped = 0;
        var failed = 0;
        var seenHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExternalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sourceCache = new Dictionary<string, NewsSource>(StringComparer.OrdinalIgnoreCase);

        foreach (var incoming in items)
        {
            try
            {
                if (incoming is null)
                {
                    skipped++;
                    _logger.LogWarning("News sync skipped item: null payload.");
                    continue;
                }

                if (!NewsUrl.IsSafeHttpUrl(incoming.Url))
                {
                    skipped++;
                    _logger.LogWarning("News sync skipped item with invalid URL. Source={Source} Title={Title}", incoming.SourceName, incoming.TitleEn);
                    continue;
                }

                var hash = NewsUrl.CanonicalHash(incoming.Url);
                if (!seenHashes.Add(hash))
                {
                    skipped++;
                    continue;
                }

                var externalId = string.IsNullOrWhiteSpace(incoming.ExternalId) ? null : incoming.ExternalId.Trim();
                if (externalId is not null)
                {
                    if (!seenExternalIds.Add(externalId) || await _store.ExistsByExternalIdAsync(externalId, cancellationToken))
                    {
                        skipped++;
                        continue;
                    }
                }

                if (await _store.ExistsByUrlHashAsync(hash, cancellationToken))
                {
                    skipped++;
                    continue;
                }

                var handle = (incoming.SourceHandle ?? string.Empty).Trim().ToLowerInvariant();
                var name = (incoming.SourceName ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(handle) || string.IsNullOrWhiteSpace(name))
                {
                    skipped++;
                    _logger.LogWarning("News sync skipped item with missing source metadata. UrlHash={Hash}", hash);
                    continue;
                }

                if (!sourceCache.TryGetValue(handle, out var source))
                {
                    source = new NewsSource
                    {
                        Id = Guid.NewGuid(),
                        Name = name,
                        Handle = handle,
                        AvatarUrl = incoming.SourceAvatarUrl,
                        Enabled = true
                    };
                    await _store.UpsertSourceAsync(source, cancellationToken);
                    sourceCache[handle] = source;
                }
                else
                {
                    // keep latest metadata
                    source.Name = name;
                    source.AvatarUrl = incoming.SourceAvatarUrl ?? source.AvatarUrl;
                }

                var titleEn = (incoming.TitleEn ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(titleEn))
                {
                    skipped++;
                    _logger.LogWarning("News sync skipped item with missing title. Source={Source}", name);
                    continue;
                }

                var imageUrl = incoming.ImageUrl;
                if (TryGetCover(incoming.SourceHandle, titleEn, imageUrl, covers, genericPatterns, out var cover))
                {
                    imageUrl = cover;
                    enrichedIncoming++;
                }

                var entity = new NewsItem
                {
                    Id = Guid.NewGuid(),
                    SourceId = source.Id,
                    TitleEn = titleEn,
                    TitleEs = string.IsNullOrWhiteSpace(incoming.TitleEs) ? null : incoming.TitleEs.Trim(),
                    Summary = string.IsNullOrWhiteSpace(incoming.Summary) ? null : incoming.Summary.Trim(),
                    Url = NewsUrl.Canonicalize(incoming.Url),
                    ImageUrl = NewsUrl.IsSafeHttpsUrl(imageUrl) ? imageUrl : null,
                    PublishedAtUtc = incoming.PublishedAtUtc.ToUniversalTime(),
                    Category = (incoming.Category ?? "general").Trim().ToLowerInvariant(),
                    Tickers = (incoming.Tickers ?? Array.Empty<string>()).Select(t => (t ?? string.Empty).Trim().ToUpperInvariant()).Where(t => t.Length > 0).Distinct().Take(10).ToArray(),
                    UrlHash = hash,
                    ExternalId = externalId
                };

                await _store.AddItemAsync(entity, cancellationToken);
                added++;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogWarning(ex, "News sync failed for item. Source={Source} Title={Title}", incoming?.SourceName, incoming?.TitleEn);
            }
        }

        if (added > 0)
        {
            await _store.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("News sync completed. Fetched={Fetched} Added={Added} Skipped={Skipped} Failed={Failed}", items.Count, added, skipped, failed);
        if (enrichedIncoming > 0 || enrichedStored > 0)
        {
            _logger.LogInformation(
                "News cover enrichment applied. Incoming={Incoming} Stored={Stored}",
                enrichedIncoming,
                enrichedStored);
        }

        return added;
    }

    private async Task<IReadOnlyDictionary<string, string>?> LoadCoversAsync(CancellationToken cancellationToken)
    {
        if (_coverSource is null)
        {
            return null;
        }

        try
        {
            return await _coverSource.GetCoversAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "News cover enrichment failed; continuing without it.");
            return null;
        }
    }

    private async Task<int> EnrichStoredItemsAsync(
        IReadOnlyDictionary<string, string>? covers,
        IReadOnlyCollection<string> genericPatterns,
        CancellationToken cancellationToken)
    {
        if (covers is null || covers.Count == 0)
        {
            return 0;
        }

        var updated = 0;
        try
        {
            var storedItems = await _store.GetRecentBySourceHandleAsync(
                CointelegraphHandle,
                limit: 200,
                cancellationToken);

            foreach (var stored in storedItems)
            {
                if (!NewsImage.IsGeneric(stored.ImageUrl, genericPatterns))
                {
                    continue;
                }

                if (!covers.TryGetValue(NewsTitle.Normalize(stored.TitleEn), out var cover))
                {
                    continue;
                }

                await _store.SetImageUrlAsync(stored.Id, cover, cancellationToken);
                updated++;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Stored news cover enrichment failed; continuing.");
        }

        return updated;
    }

    private static bool TryGetCover(
        string? sourceHandle,
        string title,
        string? imageUrl,
        IReadOnlyDictionary<string, string>? covers,
        IReadOnlyCollection<string> genericPatterns,
        out string cover)
    {
        cover = string.Empty;
        if (covers is null || covers.Count == 0 || !IsCointelegraph(sourceHandle))
        {
            return false;
        }

        if (!NewsImage.IsGeneric(imageUrl, genericPatterns))
        {
            return false;
        }

        if (!covers.TryGetValue(NewsTitle.Normalize(title), out var matched) || string.IsNullOrWhiteSpace(matched))
        {
            return false;
        }

        cover = matched;
        return true;
    }

    private static bool IsCointelegraph(string? sourceHandle) =>
        string.Equals(sourceHandle?.Trim(), CointelegraphHandle, StringComparison.OrdinalIgnoreCase);
}
