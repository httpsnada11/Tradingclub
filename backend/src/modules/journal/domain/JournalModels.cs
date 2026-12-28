namespace MyBackend.Modules.Journal.Domain;

public sealed record ManualTradeCommand(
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

public sealed record TradeModel(
    Guid Id,
    string UserId,
    Guid? ConnectedAccountId,
    string Platform,
    string Source,
    string? ExternalTradeId,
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
    string? Currency,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record TradeListFilter(
    string? Symbol,
    string? Direction,
    string? Source,
    int Limit,
    int Offset);

public interface IJournalStore
{
    Task<IReadOnlyList<TradeModel>> ListTradesAsync(
        string userId,
        TradeListFilter filter,
        CancellationToken cancellationToken);

    Task<TradeModel?> GetTradeAsync(
        string userId,
        Guid tradeId,
        CancellationToken cancellationToken);

    Task<TradeModel> CreateManualTradeAsync(
        string userId,
        ManualTradeCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<TradeMutationResult> UpdateManualTradeAsync(
        string userId,
        Guid tradeId,
        ManualTradeCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<TradeDeleteResult> SoftDeleteManualTradeAsync(
        string userId,
        Guid tradeId,
        DateTime nowUtc,
        CancellationToken cancellationToken);
}

public sealed record TradeMutationResult(TradeMutationStatus Status, TradeModel? Trade = null);

public enum TradeMutationStatus
{
    Updated,
    NotFound,
    NotManual
}

public enum TradeDeleteResult
{
    Deleted,
    NotFound,
    NotManual
}

public sealed record JournalEntryCommand(
    string EntryKind,
    string Title,
    string? ReviewPeriod,
    DateTime? PeriodStartUtc,
    DateTime? PeriodEndUtc,
    short? Rating,
    string? Summary);

public sealed record JournalEntryModel(
    Guid Id,
    string UserId,
    string EntryKind,
    string Title,
    string? ReviewPeriod,
    DateTime? PeriodStartUtc,
    DateTime? PeriodEndUtc,
    short? Rating,
    string? Summary,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record JournalEntryListFilter(
    string? EntryKind,
    int Limit,
    int Offset);

public enum EntryUpdateStatus
{
    Updated,
    NotFound,
    TooManyLinkedTrades
}

public sealed record EntryUpdateResult(EntryUpdateStatus Status, JournalEntryModel? Entry = null);

public interface IJournalEntryStore
{
    Task<IReadOnlyList<JournalEntryModel>> ListEntriesAsync(
        string userId,
        JournalEntryListFilter filter,
        CancellationToken cancellationToken);

    Task<JournalEntryModel?> GetEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalEntryModel> CreateEntryAsync(
        string userId,
        JournalEntryCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<EntryUpdateResult> UpdateEntryWithResultAsync(
        string userId,
        Guid entryId,
        JournalEntryCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<bool> DeleteEntryAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);
}

public enum LinkTradeStatus
{
    Linked,
    AlreadyLinked,
    NotFound,
    LimitExceeded,
    InvalidTrade
}

public sealed record LinkTradeResult(LinkTradeStatus Status, TradeModel? Trade = null);

public enum ReplaceLinksStatus
{
    Replaced,
    NotFound,
    LimitExceeded,
    InvalidTrade
}

public sealed record ReplaceLinksResult(ReplaceLinksStatus Status, IReadOnlyList<TradeModel>? Trades = null, bool Changed = false);

public interface IJournalEntryTradeStore
{
    Task<IReadOnlyList<TradeModel>?> ListLinkedTradesAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<LinkTradeResult> LinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<ReplaceLinksResult> ReplaceEntryTradesAsync(
        string userId,
        Guid entryId,
        IReadOnlyList<Guid> tradeIds,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<bool> UnlinkTradeAsync(
        string userId,
        Guid entryId,
        Guid tradeId,
        CancellationToken cancellationToken);
}

public sealed record JournalNoteModel(
    Guid Id,
    Guid JournalEntryId,
    string UserId,
    string Body,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public interface IJournalNoteStore
{
    Task<IReadOnlyList<JournalNoteModel>?> ListNotesAsync(
        string userId,
        Guid entryId,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<JournalNoteModel?> GetNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken);

    Task<JournalNoteModel?> CreateNoteAsync(
        string userId,
        Guid entryId,
        string body,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<JournalNoteModel?> UpdateNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        string body,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<bool> DeleteNoteAsync(
        string userId,
        Guid entryId,
        Guid noteId,
        CancellationToken cancellationToken);
}

public sealed record JournalTagCommand(
    string Name,
    string NormalizedName,
    string Kind,
    string? Color);

public sealed record JournalTagModel(
    Guid Id,
    string UserId,
    string Name,
    string NormalizedName,
    string Kind,
    string? Color,
    DateTime CreatedAtUtc);

public enum TagMutationStatus
{
    Ok,
    Duplicate,
    NotFound
}

public sealed record TagMutationResult(TagMutationStatus Status, JournalTagModel? Tag = null);

public enum AssignTagStatus
{
    Assigned,
    AlreadyAssigned,
    NotFound
}

public sealed record AssignTagResult(AssignTagStatus Status, JournalTagModel? Tag = null);

public interface IJournalTagStore
{
    Task<IReadOnlyList<JournalTagModel>> ListTagsAsync(
        string userId,
        string? kind,
        int limit,
        int offset,
        CancellationToken cancellationToken);

    Task<TagMutationResult> CreateTagAsync(
        string userId,
        JournalTagCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<TagMutationResult> UpdateTagAsync(
        string userId,
        Guid tagId,
        JournalTagCommand command,
        CancellationToken cancellationToken);

    Task<bool> DeleteTagAsync(
        string userId,
        Guid tagId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<JournalTagModel>?> ListEntryTagsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<AssignTagResult> AssignTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<bool> RemoveTagAsync(
        string userId,
        Guid entryId,
        Guid tagId,
        CancellationToken cancellationToken);
}

public sealed record JournalAttachmentMetadataModel(
    Guid Id,
    Guid JournalEntryId,
    string UserId,
    string FileName,
    string ContentType,
    int SizeBytes,
    DateTime CreatedAtUtc);

public sealed record JournalAttachmentContentModel(
    Guid Id,
    Guid JournalEntryId,
    string UserId,
    string FileName,
    string ContentType,
    int SizeBytes,
    byte[] Content,
    DateTime CreatedAtUtc);

public sealed record JournalAttachmentUploadCommand(
    string FileName,
    string ContentType,
    byte[] Content);

public enum AttachmentCreateStatus
{
    Created,
    NotFound,
    LimitExceeded
}

public sealed record AttachmentCreateResult(AttachmentCreateStatus Status, JournalAttachmentMetadataModel? Attachment = null);

public interface IJournalAttachmentStore
{
    Task<IReadOnlyList<JournalAttachmentMetadataModel>?> ListAttachmentsAsync(
        string userId,
        Guid entryId,
        CancellationToken cancellationToken);

    Task<JournalAttachmentContentModel?> GetAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken);

    Task<AttachmentCreateResult> CreateAttachmentAsync(
        string userId,
        Guid entryId,
        JournalAttachmentUploadCommand command,
        DateTime nowUtc,
        CancellationToken cancellationToken);

    Task<bool> DeleteAttachmentAsync(
        string userId,
        Guid entryId,
        Guid attachmentId,
        CancellationToken cancellationToken);
}

public sealed record PerformanceFilter(
    DateTime? FromUtc,
    DateTime? ToUtc,
    string? Symbol,
    string? Source,
    string? Currency);

public sealed record PerformanceAggregateRow(
    string Symbol,
    string Currency,
    int ClosedCount,
    int ScoredTrades,
    int UnscoredTrades,
    int WinningTrades,
    int LosingTrades,
    int BreakevenTrades,
    decimal TotalWinPnl,
    decimal TotalLossPnl,
    decimal TotalNetPnl);

public interface IJournalPerformanceStore
{
    Task<int> CountOpenTradesAsync(
        string userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PerformanceAggregateRow>> GetCurrencyAggregatesAsync(
        string userId,
        PerformanceFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PerformanceAggregateRow>> GetSymbolAggregatesAsync(
        string userId,
        PerformanceFilter filter,
        CancellationToken cancellationToken);
}
