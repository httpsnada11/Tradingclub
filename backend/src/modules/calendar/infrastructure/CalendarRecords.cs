using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Infrastructure;

public sealed class CalendarEventRecord
{
    public long SourceEventId { get; set; }
    public long SourceValueId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public string Country { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string? TitleEs { get; set; }
    public EconomicImpact Impact { get; set; }
    public string? Unit { get; set; }
    public long Multiplier { get; set; }
    public int Digits { get; set; }
    public decimal? Forecast { get; set; }
    public decimal? Previous { get; set; }
    public decimal? Actual { get; set; }
    public decimal? RevisedPrevious { get; set; }
    public long LastChangeId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public CalendarActualOutcome ActualOutcome { get; set; }
    public string? Period { get; set; }
}

public sealed class CalendarIngestStateRecord
{
    public int Id { get; set; }
    public DateTime? LastReceivedUtc { get; set; }
    public long? LastChangeId { get; set; }
    public bool? TerminalConnected { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
