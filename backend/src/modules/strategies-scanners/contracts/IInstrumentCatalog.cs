namespace MyBackend.Modules.StrategiesScanners.Contracts;

public sealed record InstrumentSummary(
    Guid Id,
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
    string? TradingViewSymbol,
    bool IsActive);

public sealed record SymbolResolutionResult(
    string RawSymbol,
    string SourceSystem,
    string BrokerServer,
    InstrumentSummary Instrument,
    string MatchKind);

/// <summary>
/// Public read contract for canonical instruments and broker symbol normalization (XM-056).
/// Cross-module consumers depend on this interface only.
/// </summary>
public interface IInstrumentCatalog
{
    Task<IReadOnlyList<InstrumentSummary>> ListActiveAsync(
        string? assetClass,
        string? query,
        CancellationToken cancellationToken);

    Task<SymbolResolutionResult?> ResolveAsync(
        string rawSymbol,
        string sourceSystem = "mt5",
        string? brokerServer = null,
        CancellationToken cancellationToken = default);

    Task<string?> ToExternalSymbolAsync(
        Guid instrumentId,
        string sourceSystem = "mt5",
        string? brokerServer = null,
        CancellationToken cancellationToken = default);

    void InvalidateCache();
}
