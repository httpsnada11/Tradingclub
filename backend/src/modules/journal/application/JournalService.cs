using System.Text.RegularExpressions;
using MyBackend.Modules.Journal.Api.Customer;
using MyBackend.Modules.Journal.Domain;
using MyBackend.Shared.Events;

namespace MyBackend.Modules.Journal.Application;

public interface IJournalService
{
    Task<IReadOnlyList<ManualTradeDto>> ListTradesAsync(
        string userId,
        string? symbol,
        string? direction,
        string? source,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<ManualTradeDto?> GetTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<ManualTradeDto>> CreateManualTradeAsync(
        string userId,
        UpsertManualTradeRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<ManualTradeDto>> UpdateManualTradeAsync(
        string userId,
        Guid tradeId,
        UpsertManualTradeRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> DeleteManualTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalEntryDto>> ListEntriesAsync(
        string userId,
        string? entryKind,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<JournalEntryDto?> GetEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalEntryDto>> CreateEntryAsync(
        string userId,
        UpsertJournalEntryRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalEntryDto>> UpdateEntryAsync(
        string userId,
        Guid entryId,
        UpsertJournalEntryRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> DeleteEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ManualTradeDto>?> ListLinkedTradesAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<ManualTradeDto>> LinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<IReadOnlyList<ManualTradeDto>>> ReplaceEntryTradesAsync(
        string userId,
        Guid entryId,
        IReadOnlyList<Guid> tradeIds,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> UnlinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalNoteDto>?> ListNotesAsync(
        string userId,
        Guid entryId,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<JournalNoteDto?> GetNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalNoteDto>> CreateNoteAsync(
        string userId,
        Guid entryId,
        UpsertJournalNoteRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalNoteDto>> UpdateNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        UpsertJournalNoteRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> DeleteNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalTagDto>> ListTagsAsync(
        string userId,
        string? kind,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalTagDto>> CreateTagAsync(
        string userId,
        UpsertJournalTagRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalTagDto>> UpdateTagAsync(
        string userId,
        Guid tagId,
        UpsertJournalTagRequest request,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> DeleteTagAsync(
        string userId,
        Guid tagId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalTagDto>?> ListEntryTagsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalTagDto>> AssignTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> RemoveTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalAttachmentDto>?> ListAttachmentsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalAttachmentContentModel?> GetAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalAttachmentDto>> CreateAttachmentAsync(
        string userId,
        Guid entryId,
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken cancellationToken);

    Task<JournalServiceStatus> DeleteAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<JournalPerformanceSummaryDto>> GetPerformanceSummaryAsync(
        string userId,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? symbol,
        string? source,
        string? currency,
        CancellationToken cancellationToken);

    Task<JournalServiceResult<IReadOnlyList<SymbolPerformanceDto>>> GetSymbolPerformanceAsync(
        string userId,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? source,
        string? currency,
        CancellationToken cancellationToken);
}

public enum JournalServiceStatus
{
    Ok,
    ValidationFailed,
    NotFound,
    Conflict
}

public sealed record JournalServiceResult<T>(
    JournalServiceStatus Status,
    T? Value = default,
    IDictionary<string, string[]>? Errors = null,
    string? Message = null);

public sealed partial class JournalService(IJournalStore store, TimeProvider clock, IEventBus? eventBus = null) : IJournalService
{
    private const decimal MaxNumericAbsValue = 999_999_999_999.99999999m; // numeric(20,8)
    private const int MaxDecimalScale = 8;
    public const int MaxSummaryLength = 5000;
    public const int MaxNoteBodyLength = 5000;
    public const int MaxCustomRangeDays = 366;

    [GeneratedRegex("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexColorRegex();

    private IJournalEntryStore EntryStore =>
        store as IJournalEntryStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalEntryStore.");

    private IJournalEntryTradeStore EntryTradeStore =>
        store as IJournalEntryTradeStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalEntryTradeStore.");

    private IJournalNoteStore NoteStore =>
        store as IJournalNoteStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalNoteStore.");

    private IJournalTagStore TagStore =>
        store as IJournalTagStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalTagStore.");

    private IJournalAttachmentStore AttachmentStore =>
        store as IJournalAttachmentStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalAttachmentStore.");

    private IJournalPerformanceStore PerformanceStore =>
        store as IJournalPerformanceStore
        ?? throw new InvalidOperationException("Configured IJournalStore does not implement IJournalPerformanceStore.");

    public const int MaxAttachmentSizeBytes = 2 * 1024 * 1024; // 2 MiB

    private static readonly HashSet<string> AllowedAttachmentContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/webp",
        "application/pdf"
    };

    public async Task<IReadOnlyList<ManualTradeDto>> ListTradesAsync(
        string userId,
        string? symbol,
        string? direction,
        string? source,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var filter = new TradeListFilter(symbol, direction, source, Math.Clamp(limit, 1, 100), Math.Max(0, offset));
        var trades = await store.ListTradesAsync(userId, filter, cancellationToken);
        return trades.Select(ToDto).ToList();
    }

    public async Task<ManualTradeDto?> GetTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var trade = await store.GetTradeAsync(userId, tradeId, cancellationToken);
        return trade is null ? null : ToDto(trade);
    }

    public async Task<JournalServiceResult<ManualTradeDto>> CreateManualTradeAsync(
        string userId,
        UpsertManualTradeRequest request,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var (command, errors) = ValidateAndNormalize(request, nowUtc);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var created = await store.CreateManualTradeAsync(userId, command, nowUtc, cancellationToken);
        return new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.Ok, Value: ToDto(created));
    }

    public async Task<JournalServiceResult<ManualTradeDto>> UpdateManualTradeAsync(
        string userId,
        Guid tradeId,
        UpsertManualTradeRequest request,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var (command, errors) = ValidateAndNormalize(request, nowUtc);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var result = await store.UpdateManualTradeAsync(userId, tradeId, command, nowUtc, cancellationToken);
        return result.Status switch
        {
            TradeMutationStatus.Updated => new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.Ok, Value: ToDto(result.Trade!)),
            TradeMutationStatus.NotManual => new JournalServiceResult<ManualTradeDto>(
                JournalServiceStatus.Conflict,
                Message: "Only manual trades can be modified through this endpoint."),
            _ => new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceStatus> DeleteManualTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await store.SoftDeleteManualTradeAsync(userId, tradeId, nowUtc, cancellationToken);
        return result switch
        {
            TradeDeleteResult.Deleted => JournalServiceStatus.Ok,
            TradeDeleteResult.NotManual => JournalServiceStatus.Conflict,
            _ => JournalServiceStatus.NotFound
        };
    }

    private static (ManualTradeCommand? Command, Dictionary<string, string[]> Errors) ValidateAndNormalize(
        UpsertManualTradeRequest req,
        DateTime nowUtc)
    {
        var errors = new Dictionary<string, string[]>();

        var rawSymbol = req.Symbol ?? string.Empty;
        var symbol = rawSymbol.Trim().ToUpperInvariant();
        if (ContainsControlChar(rawSymbol))
        {
            errors["symbol"] = ["symbol cannot contain null bytes or control characters."];
        }
        else if (symbol.Length == 0 || symbol.Length > 40)
        {
            errors["symbol"] = ["symbol is required and must be at most 40 characters."];
        }

        var direction = (req.Direction ?? string.Empty).Trim().ToLowerInvariant();
        if (direction is not ("buy" or "sell"))
        {
            errors["direction"] = ["direction must be 'buy' or 'sell'."];
        }

        if (req.Volume <= 0)
        {
            errors["volume"] = ["volume must be greater than 0."];
        }
        else if (!IsWithinNumericPrecision(req.Volume))
        {
            errors["volume"] = ["volume must fit within numeric(20,8) (max 999999999999.99999999 and 8 decimal places)."];
        }

        if (req.OpenPrice.HasValue)
        {
            if (req.OpenPrice.Value < 0)
                errors["openPrice"] = ["openPrice cannot be negative."];
            else if (!IsWithinNumericPrecision(req.OpenPrice.Value))
                errors["openPrice"] = ["openPrice must fit within numeric(20,8) (max 999999999999.99999999 and 8 decimal places)."];
        }

        if (req.ClosePrice.HasValue)
        {
            if (req.ClosePrice.Value < 0)
                errors["closePrice"] = ["closePrice cannot be negative."];
            else if (!IsWithinNumericPrecision(req.ClosePrice.Value))
                errors["closePrice"] = ["closePrice must fit within numeric(20,8) (max 999999999999.99999999 and 8 decimal places)."];
        }

        if (req.RealizedPnl.HasValue && !IsWithinNumericPrecision(req.RealizedPnl.Value))
        {
            errors["realizedPnl"] = ["realizedPnl must fit within numeric(20,8)."];
        }

        if (req.Commission.HasValue && !IsWithinNumericPrecision(req.Commission.Value))
        {
            errors["commission"] = ["commission must fit within numeric(20,8)."];
        }

        if (req.Swap.HasValue && !IsWithinNumericPrecision(req.Swap.Value))
        {
            errors["swap"] = ["swap must fit within numeric(20,8)."];
        }

        if (req.OpenedAtUtc == default)
        {
            errors["openedAtUtc"] = ["openedAtUtc is required."];
        }
        else if (ToUtc(req.OpenedAtUtc) > nowUtc)
        {
            errors["openedAtUtc"] = ["openedAtUtc cannot be in the future."];
        }

        if (req.ClosedAtUtc.HasValue && req.OpenedAtUtc != default)
        {
            if (req.ClosedAtUtc.Value < req.OpenedAtUtc)
                errors["closedAtUtc"] = ["closedAtUtc must be at or after openedAtUtc."];
            else if (ToUtc(req.ClosedAtUtc.Value) > nowUtc)
                errors["closedAtUtc"] = ["closedAtUtc cannot be in the future."];
        }

        string? currency = null;
        if (!string.IsNullOrEmpty(req.Currency))
        {
            if (ContainsControlChar(req.Currency))
            {
                errors["currency"] = ["currency cannot contain null bytes or control characters."];
            }
            else if (!string.IsNullOrWhiteSpace(req.Currency))
            {
                currency = req.Currency.Trim().ToUpperInvariant();
                if (currency.Length > 8)
                {
                    errors["currency"] = ["currency must be at most 8 characters."];
                }
            }
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new ManualTradeCommand(
            symbol,
            direction,
            req.Volume,
            req.OpenPrice,
            req.ClosePrice,
            req.OpenedAtUtc,
            req.ClosedAtUtc,
            req.RealizedPnl,
            req.Commission,
            req.Swap,
            currency), errors);
    }

    private static bool ContainsControlChar(string value)
        => value.Any(c => c == '\0' || char.IsControl(c));

    private static bool IsWithinNumericPrecision(decimal value)
    {
        if (Math.Abs(value) > MaxNumericAbsValue) return false;
        var bits = decimal.GetBits(value);
        var scale = (bits[3] >> 16) & 0x7F;
        return scale <= MaxDecimalScale;
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static ManualTradeDto ToDto(TradeModel t)
    {
        decimal? netPnl = (t.RealizedPnl ?? 0m) + (t.Commission ?? 0m) + (t.Swap ?? 0m);

        return new ManualTradeDto(
            t.Id,
            t.Platform,
            t.Source,
            t.Symbol,
            t.Direction,
            t.Volume,
            t.OpenPrice,
            t.ClosePrice,
            t.OpenedAtUtc,
            t.ClosedAtUtc,
            t.RealizedPnl,
            t.Commission,
            t.Swap,
            netPnl,
            t.Currency,
            t.CreatedAtUtc,
            t.UpdatedAtUtc);
    }

    public async Task<IReadOnlyList<JournalEntryDto>> ListEntriesAsync(
        string userId,
        string? entryKind,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var filter = new JournalEntryListFilter(entryKind, Math.Clamp(limit, 1, 100), Math.Max(0, offset));
        var entries = await EntryStore.ListEntriesAsync(userId, filter, cancellationToken);
        return entries.Select(ToEntryDto).ToList();
    }

    public async Task<JournalEntryDto?> GetEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var entry = await EntryStore.GetEntryAsync(userId, entryId, cancellationToken);
        return entry is null ? null : ToEntryDto(entry);
    }

    public async Task<JournalServiceResult<JournalEntryDto>> CreateEntryAsync(
        string userId,
        UpsertJournalEntryRequest request,
        CancellationToken cancellationToken)
    {
        var (command, errors) = ValidateAndNormalizeEntry(request);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<JournalEntryDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var created = await EntryStore.CreateEntryAsync(userId, command, nowUtc, cancellationToken);
        if (eventBus is not null)
        {
            await eventBus.PublishAsync(new JournalEntryCreatedEvent(created.Id, created.EntryKind), cancellationToken);
        }

        return new JournalServiceResult<JournalEntryDto>(JournalServiceStatus.Ok, Value: ToEntryDto(created));
    }

    public async Task<JournalServiceResult<JournalEntryDto>> UpdateEntryAsync(
        string userId,
        Guid entryId,
        UpsertJournalEntryRequest request,
        CancellationToken cancellationToken)
    {
        var (command, errors) = ValidateAndNormalizeEntry(request);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<JournalEntryDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await EntryStore.UpdateEntryWithResultAsync(userId, entryId, command, nowUtc, cancellationToken);
        if (result.Status == EntryUpdateStatus.TooManyLinkedTrades)
        {
            return new JournalServiceResult<JournalEntryDto>(
                JournalServiceStatus.ValidationFailed,
                Errors: new Dictionary<string, string[]>
                {
                    ["entryKind"] = ["A trade entry can have at most 1 linked trade. Unlink extra trades before changing from review to trade."]
                });
        }

        if (result.Status != EntryUpdateStatus.Updated || result.Entry is null)
        {
            return new JournalServiceResult<JournalEntryDto>(JournalServiceStatus.NotFound);
        }

        if (eventBus is not null)
        {
            await eventBus.PublishAsync(new JournalEntryUpdatedEvent(result.Entry.Id, result.Entry.EntryKind), cancellationToken);
        }

        return new JournalServiceResult<JournalEntryDto>(JournalServiceStatus.Ok, Value: ToEntryDto(result.Entry));
    }

    public async Task<JournalServiceStatus> DeleteEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var deleted = await EntryStore.DeleteEntryAsync(userId, entryId, cancellationToken);
        return deleted ? JournalServiceStatus.Ok : JournalServiceStatus.NotFound;
    }

    private static (JournalEntryCommand? Command, Dictionary<string, string[]> Errors) ValidateAndNormalizeEntry(
        UpsertJournalEntryRequest req)
    {
        var errors = new Dictionary<string, string[]>();

        var entryKind = (req.EntryKind ?? string.Empty).Trim().ToLowerInvariant();
        if (entryKind is not ("trade" or "review"))
        {
            errors["entryKind"] = ["entryKind must be 'trade' or 'review'."];
        }

        var rawTitle = req.Title ?? string.Empty;
        var title = rawTitle.Trim();
        if (ContainsControlChar(rawTitle))
        {
            errors["title"] = ["title cannot contain null bytes or control characters."];
        }
        else if (title.Length == 0 || title.Length > 200)
        {
            errors["title"] = ["title is required and must be at most 200 characters."];
        }

        string? reviewPeriod = null;
        DateTime? periodStartUtc = req.PeriodStartUtc;
        DateTime? periodEndUtc = req.PeriodEndUtc;

        if (entryKind == "review")
        {
            reviewPeriod = string.IsNullOrWhiteSpace(req.ReviewPeriod)
                ? null
                : req.ReviewPeriod.Trim().ToLowerInvariant();

            if (reviewPeriod is not ("daily" or "weekly" or "monthly"))
            {
                errors["reviewPeriod"] = ["reviewPeriod is required for review entries and must be 'daily', 'weekly', or 'monthly'."];
            }

            if (!periodStartUtc.HasValue || periodStartUtc.Value == default)
            {
                errors["periodStartUtc"] = ["periodStartUtc is required for review entries."];
            }

            if (!periodEndUtc.HasValue || periodEndUtc.Value == default)
            {
                errors["periodEndUtc"] = ["periodEndUtc is required for review entries."];
            }

            if (periodStartUtc.HasValue && periodStartUtc.Value != default &&
                periodEndUtc.HasValue && periodEndUtc.Value != default &&
                ToUtc(periodEndUtc.Value) <= ToUtc(periodStartUtc.Value))
            {
                errors["periodEndUtc"] = ["periodEndUtc must be after periodStartUtc."];
            }
        }
        else if (entryKind == "trade")
        {
            if (!string.IsNullOrWhiteSpace(req.ReviewPeriod))
            {
                errors["reviewPeriod"] = ["reviewPeriod must be null for trade entries."];
            }

            if (periodStartUtc.HasValue)
            {
                errors["periodStartUtc"] = ["periodStartUtc must be null for trade entries."];
            }

            if (periodEndUtc.HasValue)
            {
                errors["periodEndUtc"] = ["periodEndUtc must be null for trade entries."];
            }

            reviewPeriod = null;
            periodStartUtc = null;
            periodEndUtc = null;
        }

        if (req.Rating is < 1 or > 5)
        {
            errors["rating"] = ["rating must be between 1 and 5."];
        }

        var summary = string.IsNullOrWhiteSpace(req.Summary) ? null : req.Summary.Trim();
        if (summary is not null && summary.Length > MaxSummaryLength)
        {
            errors["summary"] = [$"summary must be at most {MaxSummaryLength} characters."];
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new JournalEntryCommand(
            entryKind,
            title,
            reviewPeriod,
            periodStartUtc,
            periodEndUtc,
            req.Rating,
            summary), errors);
    }

    private static JournalEntryDto ToEntryDto(JournalEntryModel e) => new(
        e.Id,
        e.EntryKind,
        e.Title,
        e.ReviewPeriod,
        e.PeriodStartUtc,
        e.PeriodEndUtc,
        e.Rating,
        e.Summary,
        e.CreatedAtUtc,
        e.UpdatedAtUtc);

    public async Task<IReadOnlyList<ManualTradeDto>?> ListLinkedTradesAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var trades = await EntryTradeStore.ListLinkedTradesAsync(userId, entryId, cancellationToken);
        return trades?.Select(ToDto).ToList();
    }

    public async Task<JournalServiceResult<ManualTradeDto>> LinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await EntryTradeStore.LinkTradeAsync(userId, entryId, tradeId, nowUtc, cancellationToken);
        if (result.Status == LinkTradeStatus.Linked && result.Trade is not null)
        {
            if (eventBus is not null)
            {
                var entry = await EntryStore.GetEntryAsync(userId, entryId, cancellationToken);
                if (entry is not null)
                {
                    await eventBus.PublishAsync(new JournalEntryUpdatedEvent(entry.Id, entry.EntryKind), cancellationToken);
                }
            }

            return new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.Ok, Value: ToDto(result.Trade));
        }

        return result.Status switch
        {
            LinkTradeStatus.AlreadyLinked => new JournalServiceResult<ManualTradeDto>(
                JournalServiceStatus.Conflict,
                Message: "This trade is already linked to the journal entry."),
            LinkTradeStatus.LimitExceeded => new JournalServiceResult<ManualTradeDto>(
                JournalServiceStatus.ValidationFailed,
                Errors: new Dictionary<string, string[]>
                {
                    ["tradeId"] = ["A trade entry can have at most 1 linked trade."]
                }),
            _ => new JournalServiceResult<ManualTradeDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceResult<IReadOnlyList<ManualTradeDto>>> ReplaceEntryTradesAsync(
        string userId,
        Guid entryId,
        IReadOnlyList<Guid> tradeIds,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await EntryTradeStore.ReplaceEntryTradesAsync(userId, entryId, tradeIds, nowUtc, cancellationToken);
        if (result.Status == ReplaceLinksStatus.Replaced && result.Trades is not null)
        {
            if (result.Changed && eventBus is not null)
            {
                var entry = await EntryStore.GetEntryAsync(userId, entryId, cancellationToken);
                if (entry is not null)
                {
                    await eventBus.PublishAsync(new JournalEntryUpdatedEvent(entry.Id, entry.EntryKind), cancellationToken);
                }
            }

            return new JournalServiceResult<IReadOnlyList<ManualTradeDto>>(
                JournalServiceStatus.Ok,
                Value: result.Trades.Select(ToDto).ToList());
        }

        return result.Status switch
        {
            ReplaceLinksStatus.LimitExceeded => new JournalServiceResult<IReadOnlyList<ManualTradeDto>>(
                JournalServiceStatus.ValidationFailed,
                Errors: new Dictionary<string, string[]>
                {
                    ["tradeIds"] = ["A trade entry can have at most 1 linked trade."]
                }),
            ReplaceLinksStatus.InvalidTrade => new JournalServiceResult<IReadOnlyList<ManualTradeDto>>(
                JournalServiceStatus.ValidationFailed,
                Errors: new Dictionary<string, string[]>
                {
                    ["tradeIds"] = ["One or more trades do not exist, are not owned by you, or have been deleted."]
                }),
            _ => new JournalServiceResult<IReadOnlyList<ManualTradeDto>>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceStatus> UnlinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken)
    {
        var unlinked = await EntryTradeStore.UnlinkTradeAsync(userId, entryId, tradeId, cancellationToken);
        if (!unlinked)
        {
            return JournalServiceStatus.NotFound;
        }

        if (eventBus is not null)
        {
            var entry = await EntryStore.GetEntryAsync(userId, entryId, cancellationToken);
            if (entry is not null)
            {
                await eventBus.PublishAsync(new JournalEntryUpdatedEvent(entry.Id, entry.EntryKind), cancellationToken);
            }
        }

        return JournalServiceStatus.Ok;
    }

    public async Task<IReadOnlyList<JournalNoteDto>?> ListNotesAsync(
        string userId,
        Guid entryId,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var notes = await NoteStore.ListNotesAsync(userId, entryId, Math.Clamp(limit, 1, 100), Math.Max(0, offset), cancellationToken);
        return notes?.Select(ToNoteDto).ToList();
    }

    public async Task<JournalNoteDto?> GetNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken)
    {
        var note = await NoteStore.GetNoteAsync(userId, entryId, noteId, cancellationToken);
        return note is null ? null : ToNoteDto(note);
    }

    public async Task<JournalServiceResult<JournalNoteDto>> CreateNoteAsync(
        string userId,
        Guid entryId,
        UpsertJournalNoteRequest request,
        CancellationToken cancellationToken)
    {
        var (body, errors) = ValidateNoteBody(request.Body);
        if (errors.Count > 0 || body is null)
        {
            return new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var created = await NoteStore.CreateNoteAsync(userId, entryId, body, nowUtc, cancellationToken);
        return created is null
            ? new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.NotFound)
            : new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.Ok, Value: ToNoteDto(created));
    }

    public async Task<JournalServiceResult<JournalNoteDto>> UpdateNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        UpsertJournalNoteRequest request,
        CancellationToken cancellationToken)
    {
        var (body, errors) = ValidateNoteBody(request.Body);
        if (errors.Count > 0 || body is null)
        {
            return new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var updated = await NoteStore.UpdateNoteAsync(userId, entryId, noteId, body, nowUtc, cancellationToken);
        return updated is null
            ? new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.NotFound)
            : new JournalServiceResult<JournalNoteDto>(JournalServiceStatus.Ok, Value: ToNoteDto(updated));
    }

    public async Task<JournalServiceStatus> DeleteNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken)
    {
        var deleted = await NoteStore.DeleteNoteAsync(userId, entryId, noteId, cancellationToken);
        return deleted ? JournalServiceStatus.Ok : JournalServiceStatus.NotFound;
    }

    private static (string? Body, Dictionary<string, string[]> Errors) ValidateNoteBody(string? rawBody)
    {
        var errors = new Dictionary<string, string[]>();
        var raw = rawBody ?? string.Empty;
        if (raw.Contains('\0'))
        {
            errors["body"] = ["body cannot contain null bytes."];
            return (null, errors);
        }

        var body = raw.Trim();
        if (body.Length == 0)
        {
            errors["body"] = ["body is required."];
            return (null, errors);
        }

        if (body.Length > MaxNoteBodyLength)
        {
            errors["body"] = [$"body must be at most {MaxNoteBodyLength} characters."];
            return (null, errors);
        }

        return (body, errors);
    }

    private static JournalNoteDto ToNoteDto(JournalNoteModel n) => new(
        n.Id,
        n.JournalEntryId,
        n.Body,
        n.CreatedAtUtc,
        n.UpdatedAtUtc);

    public async Task<IReadOnlyList<JournalTagDto>> ListTagsAsync(
        string userId,
        string? kind,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        var tags = await TagStore.ListTagsAsync(userId, kind, Math.Clamp(limit, 1, 100), Math.Max(0, offset), cancellationToken);
        return tags.Select(ToTagDto).ToList();
    }

    public async Task<JournalServiceResult<JournalTagDto>> CreateTagAsync(
        string userId,
        UpsertJournalTagRequest request,
        CancellationToken cancellationToken)
    {
        var (command, errors) = ValidateAndNormalizeTag(request);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<JournalTagDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await TagStore.CreateTagAsync(userId, command, nowUtc, cancellationToken);
        return result.Status switch
        {
            TagMutationStatus.Ok => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.Ok, Value: ToTagDto(result.Tag!)),
            TagMutationStatus.Duplicate => new JournalServiceResult<JournalTagDto>(
                JournalServiceStatus.Conflict,
                Message: "A tag with the same kind and name already exists."),
            _ => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceResult<JournalTagDto>> UpdateTagAsync(
        string userId,
        Guid tagId,
        UpsertJournalTagRequest request,
        CancellationToken cancellationToken)
    {
        var (command, errors) = ValidateAndNormalizeTag(request);
        if (errors.Count > 0 || command is null)
        {
            return new JournalServiceResult<JournalTagDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var result = await TagStore.UpdateTagAsync(userId, tagId, command, cancellationToken);
        return result.Status switch
        {
            TagMutationStatus.Ok => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.Ok, Value: ToTagDto(result.Tag!)),
            TagMutationStatus.Duplicate => new JournalServiceResult<JournalTagDto>(
                JournalServiceStatus.Conflict,
                Message: "A tag with the same kind and name already exists."),
            _ => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceStatus> DeleteTagAsync(
        string userId,
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var deleted = await TagStore.DeleteTagAsync(userId, tagId, cancellationToken);
        return deleted ? JournalServiceStatus.Ok : JournalServiceStatus.NotFound;
    }

    public async Task<IReadOnlyList<JournalTagDto>?> ListEntryTagsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var tags = await TagStore.ListEntryTagsAsync(userId, entryId, cancellationToken);
        return tags?.Select(ToTagDto).ToList();
    }

    public async Task<JournalServiceResult<JournalTagDto>> AssignTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var result = await TagStore.AssignTagAsync(userId, entryId, tagId, nowUtc, cancellationToken);
        return result.Status switch
        {
            AssignTagStatus.Assigned => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.Ok, Value: ToTagDto(result.Tag!)),
            AssignTagStatus.AlreadyAssigned => new JournalServiceResult<JournalTagDto>(
                JournalServiceStatus.Conflict,
                Message: "This tag is already assigned to the journal entry."),
            _ => new JournalServiceResult<JournalTagDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceStatus> RemoveTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken)
    {
        var removed = await TagStore.RemoveTagAsync(userId, entryId, tagId, cancellationToken);
        return removed ? JournalServiceStatus.Ok : JournalServiceStatus.NotFound;
    }

    private static (JournalTagCommand? Command, Dictionary<string, string[]> Errors) ValidateAndNormalizeTag(
        UpsertJournalTagRequest req)
    {
        var errors = new Dictionary<string, string[]>();

        var rawName = req.Name ?? string.Empty;
        var name = rawName.Trim();
        if (ContainsControlChar(rawName))
        {
            errors["name"] = ["name cannot contain null bytes or control characters."];
        }
        else if (name.Length == 0 || name.Length > 80)
        {
            errors["name"] = ["name is required and must be at most 80 characters."];
        }

        var rawKind = req.Kind ?? string.Empty;
        var kind = rawKind.Trim().ToLowerInvariant();
        if (kind is not ("tag" or "setup"))
        {
            errors["kind"] = ["kind must be 'tag' or 'setup'."];
        }

        string? color = null;
        if (req.Color is not null)
        {
            var trimmedColor = req.Color.Trim();
            if (trimmedColor.Length > 0)
            {
                if (!HexColorRegex().IsMatch(trimmedColor))
                {
                    errors["color"] = ["color must be a valid hex color (#RGB or #RRGGBB)."];
                }
                else
                {
                    color = trimmedColor;
                }
            }
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new JournalTagCommand(name, name.ToLowerInvariant(), kind, color), errors);
    }

    private static JournalTagDto ToTagDto(JournalTagModel t) => new(
        t.Id,
        t.Name,
        t.Kind,
        t.Color,
        t.CreatedAtUtc);

    public async Task<IReadOnlyList<JournalAttachmentDto>?> ListAttachmentsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var items = await AttachmentStore.ListAttachmentsAsync(userId, entryId, cancellationToken);
        return items?.Select(ToAttachmentDto).ToList();
    }

    public Task<JournalAttachmentContentModel?> GetAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken) =>
        AttachmentStore.GetAttachmentAsync(userId, entryId, attachmentId, cancellationToken);

    public async Task<JournalServiceResult<JournalAttachmentDto>> CreateAttachmentAsync(
        string userId,
        Guid entryId,
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        var rawFileName = fileName ?? string.Empty;
        string safeFileName;
        if (ContainsControlChar(rawFileName))
        {
            errors["fileName"] = ["fileName cannot contain null bytes or control characters."];
            safeFileName = string.Empty;
        }
        else
        {
            safeFileName = Path.GetFileName(rawFileName.Replace('\\', '/')).Trim();
            if (safeFileName.Length == 0 || safeFileName.Length > 255)
            {
                errors["fileName"] = ["fileName is required and must be at most 255 characters."];
            }
        }

        var normalizedContentType = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedAttachmentContentTypes.Contains(normalizedContentType))
        {
            errors["contentType"] = ["Only PNG, JPEG, WebP, and PDF files are allowed."];
        }

        if (content.Length == 0)
        {
            errors["file"] = ["File cannot be empty."];
        }
        else if (content.Length > MaxAttachmentSizeBytes)
        {
            errors["file"] = ["File size must not exceed 2 MiB."];
        }
        else if (AllowedAttachmentContentTypes.Contains(normalizedContentType) && !MatchesFileSignature(normalizedContentType, content))
        {
            errors["file"] = ["File content does not match the declared content type."];
        }

        if (errors.Count > 0)
        {
            return new JournalServiceResult<JournalAttachmentDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var command = new JournalAttachmentUploadCommand(safeFileName, normalizedContentType, content);
        var result = await AttachmentStore.CreateAttachmentAsync(userId, entryId, command, nowUtc, cancellationToken);
        return result.Status switch
        {
            AttachmentCreateStatus.Created => new JournalServiceResult<JournalAttachmentDto>(JournalServiceStatus.Ok, Value: ToAttachmentDto(result.Attachment!)),
            AttachmentCreateStatus.LimitExceeded => new JournalServiceResult<JournalAttachmentDto>(
                JournalServiceStatus.Conflict,
                Message: "An entry can have at most 10 attachments."),
            _ => new JournalServiceResult<JournalAttachmentDto>(JournalServiceStatus.NotFound)
        };
    }

    public async Task<JournalServiceStatus> DeleteAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var deleted = await AttachmentStore.DeleteAttachmentAsync(userId, entryId, attachmentId, cancellationToken);
        return deleted ? JournalServiceStatus.Ok : JournalServiceStatus.NotFound;
    }

    private static bool MatchesFileSignature(string contentType, ReadOnlySpan<byte> bytes) => contentType switch
    {
        "image/png" => bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A,
        "image/jpeg" => bytes.Length >= 3
            && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        "image/webp" => bytes.Length >= 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P',
        "application/pdf" => bytes.Length >= 5
            && bytes[0] == (byte)'%' && bytes[1] == (byte)'P' && bytes[2] == (byte)'D'
            && bytes[3] == (byte)'F' && bytes[4] == (byte)'-',
        _ => false
    };

    private static JournalAttachmentDto ToAttachmentDto(JournalAttachmentMetadataModel a) => new(
        a.Id,
        a.JournalEntryId,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.CreatedAtUtc);

    public async Task<JournalServiceResult<JournalPerformanceSummaryDto>> GetPerformanceSummaryAsync(
        string userId,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? symbol,
        string? source,
        string? currency,
        CancellationToken cancellationToken)
    {
        var (resolvedFrom, resolvedTo, errors) = ResolveDateRange(period, fromUtc, toUtc, clock.GetUtcNow().UtcDateTime);
        if (errors.Count > 0)
        {
            return new JournalServiceResult<JournalPerformanceSummaryDto>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var openTrades = await PerformanceStore.CountOpenTradesAsync(userId, cancellationToken);
        var rows = await PerformanceStore.GetCurrencyAggregatesAsync(
            userId,
            new PerformanceFilter(resolvedFrom, resolvedTo, symbol, source, currency),
            cancellationToken);

        var byCurrency = rows.Select(MapCurrencyPerformance).ToList();
        var closedCount = byCurrency.Sum(c => c.ClosedCount);
        var scoredTrades = byCurrency.Sum(c => c.ScoredTrades);
        var unscoredTrades = byCurrency.Sum(c => c.UnscoredTrades);

        return new JournalServiceResult<JournalPerformanceSummaryDto>(
            JournalServiceStatus.Ok,
            Value: new JournalPerformanceSummaryDto(resolvedFrom, resolvedTo, closedCount, scoredTrades, unscoredTrades, openTrades, byCurrency));
    }

    public async Task<JournalServiceResult<IReadOnlyList<SymbolPerformanceDto>>> GetSymbolPerformanceAsync(
        string userId,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? source,
        string? currency,
        CancellationToken cancellationToken)
    {
        var (resolvedFrom, resolvedTo, errors) = ResolveDateRange(period, fromUtc, toUtc, clock.GetUtcNow().UtcDateTime);
        if (errors.Count > 0)
        {
            return new JournalServiceResult<IReadOnlyList<SymbolPerformanceDto>>(JournalServiceStatus.ValidationFailed, Errors: errors);
        }

        var rows = await PerformanceStore.GetSymbolAggregatesAsync(
            userId,
            new PerformanceFilter(resolvedFrom, resolvedTo, null, source, currency),
            cancellationToken);

        var bySymbol = rows
            .Select(r =>
            {
                var m = MapCurrencyPerformance(r);
                return new SymbolPerformanceDto(
                    r.Symbol,
                    m.Currency,
                    m.ClosedCount,
                    m.ScoredTrades,
                    m.UnscoredTrades,
                    m.WinningTrades,
                    m.LosingTrades,
                    m.BreakevenTrades,
                    m.WinRate,
                    m.TotalWinPnl,
                    m.TotalLossPnl,
                    m.TotalNetPnl,
                    m.AverageWin,
                    m.AverageLoss,
                    m.ProfitFactor);
            })
            .ToList();

        return new JournalServiceResult<IReadOnlyList<SymbolPerformanceDto>>(
            JournalServiceStatus.Ok,
            Value: bySymbol);
    }

    private static (DateTime? FromUtc, DateTime? ToUtc, Dictionary<string, string[]> Errors) ResolveDateRange(
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        DateTime nowUtc)
    {
        var errors = new Dictionary<string, string[]>();
        var p = string.IsNullOrWhiteSpace(period) ? null : period.Trim().ToLowerInvariant();

        if (p == "custom")
        {
            if (!fromUtc.HasValue)
            {
                errors["fromUtc"] = ["fromUtc is required when period is 'custom'."];
            }

            if (!toUtc.HasValue)
            {
                errors["toUtc"] = ["toUtc is required when period is 'custom'."];
            }

            if (fromUtc.HasValue && toUtc.HasValue)
            {
                var from = ToUtc(fromUtc.Value);
                var to = ToUtc(toUtc.Value);
                if (from > to)
                {
                    errors["toUtc"] = ["toUtc must be on or after fromUtc."];
                }
                else if (to > nowUtc)
                {
                    errors["toUtc"] = ["toUtc cannot be in the future."];
                }
                else if ((to - from).TotalDays > MaxCustomRangeDays)
                {
                    errors["toUtc"] = [$"Custom range cannot exceed {MaxCustomRangeDays} days."];
                }

                return (from, to, errors);
            }

            return (null, null, errors);
        }

        if (p is null)
        {
            var from = fromUtc.HasValue ? ToUtc(fromUtc.Value) : (DateTime?)null;
            var to = toUtc.HasValue ? ToUtc(toUtc.Value) : (DateTime?)null;
            if (from.HasValue && to.HasValue && from.Value > to.Value)
            {
                errors["toUtc"] = ["toUtc must be on or after fromUtc."];
            }

            return (from, to, errors);
        }

        var days = p switch
        {
            "30d" => 30,
            "60d" => 60,
            "90d" => 90,
            _ => 0
        };

        if (days == 0)
        {
            errors["period"] = ["period must be '30d', '60d', '90d', or 'custom'."];
            return (null, null, errors);
        }

        return (nowUtc.AddDays(-days), nowUtc, errors);
    }

    private static CurrencyPerformanceDto MapCurrencyPerformance(PerformanceAggregateRow row)
    {
        var decided = row.WinningTrades + row.LosingTrades;
        decimal? winRate = decided > 0 ? Round2((decimal)row.WinningTrades / decided * 100m) : null;
        decimal? avgWin = row.WinningTrades > 0 ? Round2(row.TotalWinPnl / row.WinningTrades) : null;
        decimal? avgLoss = row.LosingTrades > 0 ? Round2(row.TotalLossPnl / row.LosingTrades) : null; // remains negative
        decimal? profitFactor = row.TotalLossPnl < 0m ? Round2(row.TotalWinPnl / Math.Abs(row.TotalLossPnl)) : null;

        return new CurrencyPerformanceDto(
            row.Currency,
            row.ClosedCount,
            row.ScoredTrades,
            row.UnscoredTrades,
            row.WinningTrades,
            row.LosingTrades,
            row.BreakevenTrades,
            winRate,
            Round2(row.TotalWinPnl),
            Round2(row.TotalLossPnl),
            Round2(row.TotalNetPnl),
            avgWin,
            avgLoss,
            profitFactor);
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
