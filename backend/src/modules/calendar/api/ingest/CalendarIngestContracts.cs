using MyBackend.Modules.Calendar.Application;

namespace MyBackend.Modules.Calendar.Api.Ingest;

public sealed record CalendarIngestRequest(
    long? LastChangeId,
    List<CalendarIngestEventDto>? Events,
    bool? TerminalConnected);

public sealed record CalendarIngestEventDto(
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
    string? ActualOutcome,
    string? Period,
    string? StartsAtServer,
    int? ServerGmtOffsetSecondsAtSend)
{
    public CalendarEventInput ToInput(long? batchChangeId) => new(
        SourceEventId,
        SourceValueId,
        StartsAtUtc,
        Country,
        Currency,
        TitleEn,
        TitleEs,
        Impact,
        Unit,
        Multiplier,
        Digits,
        Forecast,
        Previous,
        Actual,
        RevisedPrevious,
        LastChangeId != 0 ? LastChangeId : batchChangeId ?? 0,
        ActualOutcome,
        Period,
        StartsAtServer,
        ServerGmtOffsetSecondsAtSend);
}

public sealed record CalendarIngestErrorDto(int Index, IReadOnlyList<string> Messages);

public sealed record CalendarIngestResponse(
    int Inserted,
    int Updated,
    int Unchanged,
    int Rejected,
    IReadOnlyList<CalendarIngestErrorDto> Errors)
{
    public static CalendarIngestResponse From(CalendarIngestResult result) => new(
        result.Inserted,
        result.Updated,
        result.Unchanged,
        result.Rejected,
        result.Errors.Select(error => new CalendarIngestErrorDto(error.Index, error.Messages)).ToList());
}
