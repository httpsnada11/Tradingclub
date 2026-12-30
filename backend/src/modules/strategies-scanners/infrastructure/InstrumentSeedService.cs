using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.StrategiesScanners.Contracts;

namespace MyBackend.Modules.StrategiesScanners.Infrastructure;

/// <summary>
/// Idempotent seeder for reference canonical instrument definitions and common cross-broker aliases.
/// Contains strictly static market metadata (never fake prices, candles, trades, or scanner hits).
/// </summary>
public sealed class InstrumentSeedService
{
    private sealed record SeedInstrument(
        string CanonicalSymbol,
        string DisplayName,
        string AssetClass,
        string BaseCurrency,
        string QuoteCurrency,
        int Digits,
        decimal TickSize,
        decimal ContractSize,
        decimal LotMin,
        decimal LotMax,
        decimal LotStep,
        string TradingViewSymbol,
        string[] GlobalAliases);

    private static readonly SeedInstrument[] SeedDefinitions =
    [
        new("EURUSD", "Euro / US Dollar", "forex", "EUR", "USD", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:EURUSD", ["EUR/USD"]),
        new("GBPUSD", "British Pound / US Dollar", "forex", "GBP", "USD", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:GBPUSD", ["GBP/USD"]),
        new("USDJPY", "US Dollar / Japanese Yen", "forex", "USD", "JPY", 3, 0.001m, 100000m, 0.01m, 100m, 0.01m, "FX:USDJPY", ["USD/JPY"]),
        new("USDCHF", "US Dollar / Swiss Franc", "forex", "USD", "CHF", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:USDCHF", ["USD/CHF"]),
        new("AUDUSD", "Australian Dollar / US Dollar", "forex", "AUD", "USD", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:AUDUSD", ["AUD/USD"]),
        new("NZDUSD", "New Zealand Dollar / US Dollar", "forex", "NZD", "USD", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:NZDUSD", ["NZD/USD"]),
        new("USDCAD", "US Dollar / Canadian Dollar", "forex", "USD", "CAD", 5, 0.00001m, 100000m, 0.01m, 100m, 0.01m, "FX:USDCAD", ["USD/CAD"]),
        new("XAUUSD", "Gold / US Dollar", "metal", "XAU", "USD", 2, 0.01m, 100m, 0.01m, 50m, 0.01m, "OANDA:XAUUSD", ["GOLD", "XAU/USD"]),
        new("XAGUSD", "Silver / US Dollar", "metal", "XAG", "USD", 3, 0.001m, 5000m, 0.01m, 50m, 0.01m, "OANDA:XAGUSD", ["SILVER", "XAG/USD"]),
        new("BTCUSD", "Bitcoin / US Dollar", "crypto", "BTC", "USD", 2, 0.01m, 1m, 0.01m, 20m, 0.01m, "BITSTAMP:BTCUSD", ["XBTUSD", "BTC/USD"]),
    ];

    private readonly AppDbContext _db;
    private readonly IInstrumentCatalog _catalog;

    public InstrumentSeedService(AppDbContext db, IInstrumentCatalog catalog)
    {
        _db = db;
        _catalog = catalog;
    }

    public async Task<int> SeedAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var existingInstruments = await _db.Set<InstrumentRecord>()
            .ToDictionaryAsync(i => i.CanonicalSymbol, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var existingMappings = await _db.Set<InstrumentSymbolMappingRecord>()
            .Select(m => new { m.SourceSystem, m.BrokerServer, m.ExternalSymbol })
            .ToListAsync(cancellationToken);

        var mappingKeys = existingMappings
            .Select(m => $"{m.SourceSystem}|{m.BrokerServer}|{m.ExternalSymbol}".ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);

        var changed = 0;
        foreach (var def in SeedDefinitions)
        {
            if (!existingInstruments.TryGetValue(def.CanonicalSymbol, out var instrument))
            {
                instrument = new InstrumentRecord
                {
                    Id = Guid.NewGuid(),
                    CanonicalSymbol = def.CanonicalSymbol,
                    DisplayName = def.DisplayName,
                    AssetClass = def.AssetClass,
                    BaseCurrency = def.BaseCurrency,
                    QuoteCurrency = def.QuoteCurrency,
                    Digits = def.Digits,
                    TickSize = def.TickSize,
                    ContractSize = def.ContractSize,
                    LotMin = def.LotMin,
                    LotMax = def.LotMax,
                    LotStep = def.LotStep,
                    TradingViewSymbol = def.TradingViewSymbol,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                };
                _db.Set<InstrumentRecord>().Add(instrument);
                existingInstruments[def.CanonicalSymbol] = instrument;
                changed++;
            }

            foreach (var alias in def.GlobalAliases)
            {
                var normalizedAlias = alias.Trim().ToUpperInvariant();
                var key = $"GLOBAL||{normalizedAlias}";
                if (mappingKeys.Add(key))
                {
                    _db.Set<InstrumentSymbolMappingRecord>().Add(new InstrumentSymbolMappingRecord
                    {
                        Id = Guid.NewGuid(),
                        InstrumentId = instrument.Id,
                        SourceSystem = "global",
                        BrokerServer = string.Empty,
                        ExternalSymbol = normalizedAlias,
                        Priority = 100,
                        IsActive = true,
                        CreatedAtUtc = now,
                        UpdatedAtUtc = now,
                    });
                    changed++;
                }
            }
        }

        if (changed > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
            _catalog.InvalidateCache();
        }

        return changed;
    }
}
