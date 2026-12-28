namespace MyBackend.Modules.Calendar;

/// <summary>
/// Configuration for the calendar module. The provider is selectable so the
/// deterministic mock feed can be used in development while production reads
/// batches posted by the MT5 bridge.
/// </summary>
public sealed class CalendarOptions
{
    public const string SectionName = "Calendar";
    public const string MockProvider = "Mock";
    public const string MetaQuotesProvider = "MetaQuotes";
    public const string ShowMyTradesProvider = "ShowMyTrades";

    public string Provider { get; set; } = MockProvider;

    /// <summary>Data is reported stale when the last accepted ingest is older than this.</summary>
    public int StaleAfterMinutes { get; set; } = 15;

    /// <summary>
    /// IANA/Windows timezone ID used as the base rule for broker server event times.
    /// Required in Production/Staging when Provider is MetaQuotes. No default is assumed.
    /// </summary>
    public string ServerTimeZone { get; set; } = string.Empty;

    /// <summary>
    /// Fixed whole-hour shift applied on top of ServerTimeZone local time to model the broker server clock.
    /// Example: America/New_York + 7 hours. Required in Production/Staging when Provider is MetaQuotes.
    /// </summary>
    public int? ServerTimeZoneShiftHours { get; set; }

    public CalendarIngestOptions Ingest { get; set; } = new();

    public ShowMyTradesCalendarOptions ShowMyTrades { get; set; } = new();
}

public sealed class ShowMyTradesCalendarOptions
{
    public string BaseUrl { get; set; } = "https://showmytrades.com/api/public/calendar/v1";
    public string Currencies { get; set; } = "USD,EUR,GBP,JPY,AUD,NZD,CAD,CHF,CNY";
    public string Impact { get; set; } = "high,medium,low";
    public int Days { get; set; } = 7;
    public int CacheMinutes { get; set; } = 15;
}

public sealed class CalendarIngestOptions
{
    /// <summary>
    /// Dedicated machine credential. Keep this in configuration, environment
    /// variables or a secret store. It is never logged and can be rotated by
    /// replacing the value and restarting the bridge.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    public string ApiKeyHeader { get; set; } = "X-Calendar-Api-Key";

    public int MaxBatchSize { get; set; } = 1000;

    /// <summary>Maximum request body size in bytes for /api/calendar/ingest.</summary>
    public int MaxBodyBytes { get; set; } = 256 * 1024;

    public int RateLimitPerMinute { get; set; } = 60;

    public int RateWindowSeconds { get; set; } = 60;

    /// <summary>Events older than this many days are rejected as out of range.</summary>
    public int PastWindowDays { get; set; } = 730;

    /// <summary>Events further ahead than this many days are rejected as out of range.</summary>
    public int FutureWindowDays { get; set; } = 730;
}
