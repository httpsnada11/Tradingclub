using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MyBackend.Data;
using MyBackend.Modules.StrategiesScanners.Contracts;
using MyBackend.Modules.StrategiesScanners.Infrastructure;

namespace MyBackend.Modules.StrategiesScanners.Application;

public static class InstrumentValidation
{
    public static readonly IReadOnlySet<string> AllowedAssetClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "forex",
        "metal",
        "crypto",
        "index",
        "commodity",
        "equity",
    };

    public static readonly IReadOnlySet<string> AllowedSourceSystems = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "mt5",
        "tradingview",
        "calendar",
        "news",
        "feed",
        "global",
    };

    public static string NormalizeSymbol(string? symbol) =>
        (symbol ?? string.Empty).Trim().ToUpperInvariant();

    public static string NormalizeSourceSystem(string? sourceSystem) =>
        string.IsNullOrWhiteSpace(sourceSystem) ? "mt5" : sourceSystem.Trim().ToLowerInvariant();

    public static string NormalizeBrokerServer(string? brokerServer) =>
        (brokerServer ?? string.Empty).Trim();

    public static string NormalizeAssetClass(string? assetClass) =>
        (assetClass ?? string.Empty).Trim().ToLowerInvariant();
}

public sealed class InstrumentCatalogService : IInstrumentCatalog
{
    public const string CacheKey = "strategies-scanners:instrument-catalog:v1";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private static readonly string[] KnownDotSuffixes =
    [
        ".RAW", ".PRO", ".ECN", ".STD", ".CASH", ".ZERO", ".MICRO", ".CENT", ".PLUS",
        ".A", ".R", ".C", ".I", ".M", ".S", ".Z", ".SB",
        "_RAW", "_PRO", "_ECN", "_STD", "_I", "_M",
    ];

    private sealed record CatalogMapping(
        Guid InstrumentId,
        string SourceSystem,
        string BrokerServer,
        string ExternalSymbol,
        int Priority);

    private sealed record CatalogSnapshot(
        IReadOnlyDictionary<Guid, InstrumentSummary> ById,
        IReadOnlyDictionary<string, InstrumentSummary> ByCanonical,
        IReadOnlyList<InstrumentSummary> ActiveOrdered,
        IReadOnlyList<CatalogMapping> MappingsOrdered);

    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    public InstrumentCatalogService(AppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlyList<InstrumentSummary>> ListActiveAsync(
        string? assetClass,
        string? query,
        CancellationToken cancellationToken)
    {
        var snapshot = await LoadSnapshotAsync(cancellationToken);
        IEnumerable<InstrumentSummary> items = snapshot.ActiveOrdered;

        if (!string.IsNullOrWhiteSpace(assetClass))
        {
            var normalizedClass = InstrumentValidation.NormalizeAssetClass(assetClass);
            items = items.Where(i => string.Equals(i.AssetClass, normalizedClass, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            items = items.Where(i =>
                i.CanonicalSymbol.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.BaseCurrency.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.QuoteCurrency.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return items.ToList();
    }

    public async Task<SymbolResolutionResult?> ResolveAsync(
        string rawSymbol,
        string sourceSystem = "mt5",
        string? brokerServer = null,
        CancellationToken cancellationToken = default)
    {
        var trimmedRaw = (rawSymbol ?? string.Empty).Trim();
        if (trimmedRaw.Length == 0)
        {
            return null;
        }

        var normalizedSource = InstrumentValidation.NormalizeSourceSystem(sourceSystem);
        var normalizedBroker = InstrumentValidation.NormalizeBrokerServer(brokerServer);
        var upperRaw = trimmedRaw.ToUpperInvariant();
        var snapshot = await LoadSnapshotAsync(cancellationToken);

        // 1. Exact broker-scoped mapping (source + broker + external_symbol).
        if (normalizedBroker.Length > 0)
        {
            var brokerMatch = snapshot.MappingsOrdered.FirstOrDefault(m =>
                string.Equals(m.SourceSystem, normalizedSource, StringComparison.OrdinalIgnoreCase)
                && string.Equals(m.BrokerServer, normalizedBroker, StringComparison.OrdinalIgnoreCase)
                && string.Equals(m.ExternalSymbol, upperRaw, StringComparison.OrdinalIgnoreCase));

            if (brokerMatch is not null && snapshot.ById.TryGetValue(brokerMatch.InstrumentId, out var brokerInstrument))
            {
                return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, brokerInstrument, "exact_broker");
            }
        }

        // 2. Source-wide exact mapping (source + "" + external_symbol).
        var sourceGlobalMatch = snapshot.MappingsOrdered.FirstOrDefault(m =>
            string.Equals(m.SourceSystem, normalizedSource, StringComparison.OrdinalIgnoreCase)
            && m.BrokerServer.Length == 0
            && string.Equals(m.ExternalSymbol, upperRaw, StringComparison.OrdinalIgnoreCase));

        if (sourceGlobalMatch is not null && snapshot.ById.TryGetValue(sourceGlobalMatch.InstrumentId, out var sourceInstrument))
        {
            return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, sourceInstrument, "exact_source");
        }

        // 3. Cross-source global alias ("global" + "" + external_symbol).
        if (!string.Equals(normalizedSource, "global", StringComparison.OrdinalIgnoreCase))
        {
            var globalAlias = snapshot.MappingsOrdered.FirstOrDefault(m =>
                string.Equals(m.SourceSystem, "global", StringComparison.OrdinalIgnoreCase)
                && m.BrokerServer.Length == 0
                && string.Equals(m.ExternalSymbol, upperRaw, StringComparison.OrdinalIgnoreCase));

            if (globalAlias is not null && snapshot.ById.TryGetValue(globalAlias.InstrumentId, out var aliasInstrument))
            {
                return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, aliasInstrument, "alias_global");
            }
        }

        // 4. Direct match against canonical symbol.
        if (snapshot.ByCanonical.TryGetValue(upperRaw, out var directCanonical))
        {
            return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, directCanonical, "canonical");
        }

        // 5. Conservative suffix-stripping fallback (e.g. XAUUSDm, EURUSD.raw, GBPUSD.pro).
        var stripped = TryStripBrokerSuffix(trimmedRaw);
        if (stripped is not null)
        {
            if (snapshot.ByCanonical.TryGetValue(stripped, out var strippedCanonical))
            {
                return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, strippedCanonical, "suffix_stripped");
            }

            var strippedAlias = snapshot.MappingsOrdered.FirstOrDefault(m =>
                (string.Equals(m.SourceSystem, normalizedSource, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(m.SourceSystem, "global", StringComparison.OrdinalIgnoreCase))
                && m.BrokerServer.Length == 0
                && string.Equals(m.ExternalSymbol, stripped, StringComparison.OrdinalIgnoreCase));

            if (strippedAlias is not null && snapshot.ById.TryGetValue(strippedAlias.InstrumentId, out var strippedInstrument))
            {
                return new SymbolResolutionResult(trimmedRaw, normalizedSource, normalizedBroker, strippedInstrument, "suffix_stripped");
            }
        }

        return null;
    }

    public async Task<string?> ToExternalSymbolAsync(
        Guid instrumentId,
        string sourceSystem = "mt5",
        string? brokerServer = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedSource = InstrumentValidation.NormalizeSourceSystem(sourceSystem);
        var normalizedBroker = InstrumentValidation.NormalizeBrokerServer(brokerServer);
        var snapshot = await LoadSnapshotAsync(cancellationToken);

        if (!snapshot.ById.TryGetValue(instrumentId, out var instrument))
        {
            return null;
        }

        if (normalizedBroker.Length > 0)
        {
            var brokerSpecific = snapshot.MappingsOrdered.FirstOrDefault(m =>
                m.InstrumentId == instrumentId
                && string.Equals(m.SourceSystem, normalizedSource, StringComparison.OrdinalIgnoreCase)
                && string.Equals(m.BrokerServer, normalizedBroker, StringComparison.OrdinalIgnoreCase));

            if (brokerSpecific is not null)
            {
                return brokerSpecific.ExternalSymbol;
            }
        }

        var sourceDefault = snapshot.MappingsOrdered.FirstOrDefault(m =>
            m.InstrumentId == instrumentId
            && string.Equals(m.SourceSystem, normalizedSource, StringComparison.OrdinalIgnoreCase)
            && m.BrokerServer.Length == 0);

        if (sourceDefault is not null)
        {
            return sourceDefault.ExternalSymbol;
        }

        if (string.Equals(normalizedSource, "tradingview", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(instrument.TradingViewSymbol))
        {
            return instrument.TradingViewSymbol;
        }

        return instrument.CanonicalSymbol;
    }

    public void InvalidateCache() => _cache.Remove(CacheKey);

    private static string? TryStripBrokerSuffix(string trimmedRaw)
    {
        var upper = trimmedRaw.ToUpperInvariant();
        foreach (var suffix in KnownDotSuffixes)
        {
            if (upper.EndsWith(suffix, StringComparison.Ordinal) && upper.Length > suffix.Length + 2)
            {
                return upper[..^suffix.Length];
            }
        }

        // Handle Exness-style lowercase 'm' mini suffix (e.g. XAUUSDm, EURUSDm).
        if (trimmedRaw.Length >= 7 && trimmedRaw[^1] == 'm')
        {
            return trimmedRaw[..^1].ToUpperInvariant();
        }

        return null;
    }

    private async Task<CatalogSnapshot> LoadSnapshotAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(CacheKey, out CatalogSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var instruments = await _db.Set<InstrumentRecord>()
            .AsNoTracking()
            .Where(i => i.IsActive)
            .OrderBy(i => i.AssetClass)
            .ThenBy(i => i.CanonicalSymbol)
            .Select(i => new InstrumentSummary(
                i.Id,
                i.CanonicalSymbol,
                i.DisplayName,
                i.AssetClass,
                i.BaseCurrency,
                i.QuoteCurrency,
                i.Digits,
                i.TickSize,
                i.ContractSize,
                i.LotMin,
                i.LotMax,
                i.LotStep,
                i.TradingViewSymbol,
                i.IsActive))
            .ToListAsync(cancellationToken);

        var byId = instruments.ToDictionary(i => i.Id);
        var byCanonical = instruments.ToDictionary(i => i.CanonicalSymbol, StringComparer.OrdinalIgnoreCase);

        var mappings = await _db.Set<InstrumentSymbolMappingRecord>()
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Priority)
            .ThenBy(m => m.ExternalSymbol)
            .Select(m => new CatalogMapping(
                m.InstrumentId,
                m.SourceSystem,
                m.BrokerServer,
                m.ExternalSymbol,
                m.Priority))
            .ToListAsync(cancellationToken);

        var activeMappings = mappings.Where(m => byId.ContainsKey(m.InstrumentId)).ToList();
        var snapshot = new CatalogSnapshot(byId, byCanonical, instruments, activeMappings);
        _cache.Set(CacheKey, snapshot, CacheDuration);
        return snapshot;
    }
}
