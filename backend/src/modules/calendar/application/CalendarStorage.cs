using MyBackend.Modules.Calendar.Domain;

namespace MyBackend.Modules.Calendar.Application;

/// <summary>
/// Persistence-facing representation of one MetaQuotes calendar value. Numeric
/// fields stay in their raw form; <see cref="CalendarValueFormatter"/> turns them
/// into display strings when the provider reads them.
/// </summary>
public sealed record CalendarStoredEvent(
    long SourceEventId,
    long SourceValueId,
    DateTimeOffset StartsAtUtc,
    string Country,
    string Currency,
    string TitleEn,
    string? TitleEs,
    EconomicImpact Impact,
    string? Unit,
    long Multiplier,
    int Digits,
    decimal? Forecast,
    decimal? Previous,
    decimal? Actual,
    decimal? RevisedPrevious,
    long LastChangeId,
    DateTimeOffset UpdatedAtUtc,
    CalendarActualOutcome ActualOutcome = CalendarActualOutcome.None,
    string? Period = null);

public sealed record CalendarEventInput(
    long SourceEventId,
    long SourceValueId,
    DateTimeOffset StartsAtUtc,
    string? Country,
    string? Currency,
    string? TitleEn,
    string? TitleEs,
    string? Impact,
    string? Unit,
    long Multiplier,
    int Digits,
    decimal? Forecast,
    decimal? Previous,
    decimal? Actual,
    decimal? RevisedPrevious,
    long LastChangeId,
    string? ActualOutcome = null,
    string? Period = null,
    string? StartsAtServer = null,
    int? ServerGmtOffsetSecondsAtSend = null);

public enum CalendarUpsertKind
{
    Inserted,
    Updated,
    Unchanged,
}

public sealed record CalendarUpsertResult(CalendarUpsertKind Kind, CalendarStoredEvent Event);

public sealed record CalendarStoreState(DateTimeOffset? LastReceivedUtc, long? LastChangeId, bool? TerminalConnected);

/// <summary>
/// Storage port owned by the calendar module. The EF implementation lives in
/// infrastructure; application code only sees this interface.
/// </summary>
public interface ICalendarEventStore
{
    Task<IReadOnlyList<CalendarStoredEvent>> GetAllAsync(CancellationToken cancellationToken);

    async Task<IReadOnlyList<CalendarStoredEvent>> GetRangeAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        EconomicImpact? impact,
        string? currency,
        CancellationToken cancellationToken)
    {
        var rows = await GetAllAsync(cancellationToken);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();

        return rows
            .Where(row => row.StartsAtUtc >= fromUtc && row.StartsAtUtc <= toUtc)
            .Where(row => impact is null || row.Impact == impact)
            .Where(row => normalizedCurrency is null
                || string.Equals(row.Currency, normalizedCurrency, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.StartsAtUtc)
            .ThenBy(row => row.SourceEventId)
            .ThenBy(row => row.SourceValueId)
            .ToList();
    }

    Task<CalendarUpsertResult> UpsertAsync(
        CalendarStoredEvent item,
        CancellationToken cancellationToken);

    Task RecordReceiptAsync(
        DateTimeOffset receivedAtUtc,
        long? lastChangeId,
        bool? terminalConnected,
        CancellationToken cancellationToken);

    Task<CalendarStoreState> GetStateAsync(CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
