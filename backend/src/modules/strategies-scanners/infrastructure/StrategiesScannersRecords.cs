namespace MyBackend.Modules.StrategiesScanners.Infrastructure;

public sealed class InstrumentRecord
{
    public Guid Id { get; set; }
    public string CanonicalSymbol { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AssetClass { get; set; } = "forex";
    public string BaseCurrency { get; set; } = string.Empty;
    public string QuoteCurrency { get; set; } = string.Empty;
    public int Digits { get; set; } = 5;
    public decimal TickSize { get; set; }
    public decimal ContractSize { get; set; }
    public decimal LotMin { get; set; } = 0.01m;
    public decimal LotMax { get; set; } = 100m;
    public decimal LotStep { get; set; } = 0.01m;
    public string? TradingViewSymbol { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<InstrumentSymbolMappingRecord> SymbolMappings { get; set; } = new List<InstrumentSymbolMappingRecord>();
    public ICollection<StrategyInstrumentRecord> StrategyInstruments { get; set; } = new List<StrategyInstrumentRecord>();
    public ICollection<ScannerHitRecord> ScannerHits { get; set; } = new List<ScannerHitRecord>();
}

public sealed class InstrumentSymbolMappingRecord
{
    public Guid Id { get; set; }
    public Guid InstrumentId { get; set; }
    public string SourceSystem { get; set; } = "mt5";
    public string BrokerServer { get; set; } = string.Empty;
    public string ExternalSymbol { get; set; } = string.Empty;
    public int Priority { get; set; } = 100;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public InstrumentRecord Instrument { get; set; } = null!;
}

public sealed class StrategyRecord
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = "momentum";
    public string Status { get; set; } = "draft";
    public string MinSubscriptionTier { get; set; } = "free";
    public string DefaultTimeframe { get; set; } = "H1";
    public string AllowedRegimesJson { get; set; } = "[]";
    public string ParametersJson { get; set; } = "{}";
    public int Version { get; set; } = 1;
    public string? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<StrategyInstrumentRecord> StrategyInstruments { get; set; } = new List<StrategyInstrumentRecord>();
    public ICollection<ScannerRecord> Scanners { get; set; } = new List<ScannerRecord>();
}

public sealed class StrategyInstrumentRecord
{
    public Guid StrategyId { get; set; }
    public Guid InstrumentId { get; set; }
    public string OverrideParametersJson { get; set; } = "{}";
    public DateTime CreatedAtUtc { get; set; }

    public StrategyRecord Strategy { get; set; } = null!;
    public InstrumentRecord Instrument { get; set; } = null!;
}

public sealed class ScannerRecord
{
    public Guid Id { get; set; }
    public Guid StrategyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Timeframe { get; set; } = "H1";
    public int PollIntervalSeconds { get; set; } = 300;
    public bool IsEnabled { get; set; } = true;
    public DateTime? LastRunAtUtc { get; set; }
    public string? LastStatus { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public StrategyRecord Strategy { get; set; } = null!;
    public ICollection<ScannerRunRecord> Runs { get; set; } = new List<ScannerRunRecord>();
    public ICollection<ScannerHitRecord> Hits { get; set; } = new List<ScannerHitRecord>();
    public ICollection<UserScannerSubscriptionRecord> Subscriptions { get; set; } = new List<UserScannerSubscriptionRecord>();
}

public sealed class ScannerRunRecord
{
    public Guid Id { get; set; }
    public Guid ScannerId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public string Status { get; set; } = "running";
    public int SymbolsEvaluated { get; set; }
    public int HitsFound { get; set; }
    public string? ErrorSummary { get; set; }

    public ScannerRecord Scanner { get; set; } = null!;
    public ICollection<ScannerHitRecord> Hits { get; set; } = new List<ScannerHitRecord>();
}

public sealed class ScannerHitRecord
{
    public Guid Id { get; set; }
    public Guid ScannerRunId { get; set; }
    public Guid ScannerId { get; set; }
    public Guid StrategyId { get; set; }
    public Guid InstrumentId { get; set; }
    public string Timeframe { get; set; } = "H1";
    public DateTime BarTimeUtc { get; set; }
    public string Direction { get; set; } = "NEUTRAL";
    public int Score { get; set; }
    public string? Regime { get; set; }
    public string ReasonCodesJson { get; set; } = "[]";
    public string MetadataJson { get; set; } = "{}";
    public DateTime CreatedAtUtc { get; set; }

    public ScannerRunRecord ScannerRun { get; set; } = null!;
    public ScannerRecord Scanner { get; set; } = null!;
    public StrategyRecord Strategy { get; set; } = null!;
    public InstrumentRecord Instrument { get; set; } = null!;
}

public sealed class UserScannerSubscriptionRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ScannerId { get; set; }
    public bool AlertsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ScannerRecord Scanner { get; set; } = null!;
}
