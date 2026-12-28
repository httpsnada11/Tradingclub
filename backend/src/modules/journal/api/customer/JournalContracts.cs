namespace MyBackend.Modules.Journal.Api.Customer;

public sealed record UpsertManualTradeRequest(
    string Symbol,
    string Direction,
    decimal Volume,
    decimal? OpenPrice,
    decimal? ClosePrice,
    DateTime OpenedAtUtc,
    DateTime? ClosedAtUtc,
    decimal? RealizedPnl,
    decimal? Commission,
    decimal? Swap,
    string? Currency);

public sealed record ManualTradeDto(
    Guid Id,
    string Platform,
    string Source,
    string Symbol,
    string Direction,
    decimal Volume,
    decimal? OpenPrice,
    decimal? ClosePrice,
    DateTime OpenedAtUtc,
    DateTime? ClosedAtUtc,
    decimal? RealizedPnl,
    decimal? Commission,
    decimal? Swap,
    decimal? NetPnl,
    string? Currency,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record UpsertJournalEntryRequest(
    string EntryKind,
    string Title,
    string? ReviewPeriod,
    DateTime? PeriodStartUtc,
    DateTime? PeriodEndUtc,
    short? Rating,
    string? Summary);

public sealed record JournalEntryDto(
    Guid Id,
    string EntryKind,
    string Title,
    string? ReviewPeriod,
    DateTime? PeriodStartUtc,
    DateTime? PeriodEndUtc,
    short? Rating,
    string? Summary,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record ReplaceEntryTradesRequest(IReadOnlyList<Guid> TradeIds);

public sealed record UpsertJournalNoteRequest(string Body);

public sealed record JournalNoteDto(
    Guid Id,
    Guid JournalEntryId,
    string Body,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record UpsertJournalTagRequest(
    string Name,
    string Kind,
    string? Color);

public sealed record JournalTagDto(
    Guid Id,
    string Name,
    string Kind,
    string? Color,
    DateTime CreatedAtUtc);

public sealed record JournalAttachmentDto(
    Guid Id,
    Guid JournalEntryId,
    string FileName,
    string ContentType,
    int SizeBytes,
    DateTime CreatedAtUtc);

public sealed record CurrencyPerformanceDto(
    string Currency,
    int ClosedCount,
    int ScoredTrades,
    int UnscoredTrades,
    int WinningTrades,
    int LosingTrades,
    int BreakevenTrades,
    decimal? WinRate,
    decimal TotalWinPnl,
    decimal TotalLossPnl,
    decimal TotalNetPnl,
    decimal? AverageWin,
    decimal? AverageLoss,
    decimal? ProfitFactor);

public sealed record SymbolPerformanceDto(
    string Symbol,
    string Currency,
    int ClosedCount,
    int ScoredTrades,
    int UnscoredTrades,
    int WinningTrades,
    int LosingTrades,
    int BreakevenTrades,
    decimal? WinRate,
    decimal TotalWinPnl,
    decimal TotalLossPnl,
    decimal TotalNetPnl,
    decimal? AverageWin,
    decimal? AverageLoss,
    decimal? ProfitFactor);

/// <summary>
/// Journal performance summary filtered by <c>closed_at_utc</c>.
/// <para><c>UnscoredTrades</c> counts closed trades in the period whose <c>realized_pnl</c> is null.</para>
/// <para><c>OpenTrades</c> counts the user's currently open trades (<c>closed_at_utc</c> is null), unaffected by the period filter.</para>
/// </summary>
public sealed record JournalPerformanceSummaryDto(
    DateTime? FromUtc,
    DateTime? ToUtc,
    int ClosedCount,
    int ScoredTrades,
    int UnscoredTrades,
    int OpenTrades,
    IReadOnlyList<CurrencyPerformanceDto> ByCurrency);
