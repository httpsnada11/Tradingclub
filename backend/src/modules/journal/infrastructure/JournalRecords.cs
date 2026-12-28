namespace MyBackend.Modules.Journal.Infrastructure;

public sealed class ConnectedAccountRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string Broker { get; set; } = string.Empty;
    public string Server { get; set; } = string.Empty;
    public string ExternalAccountId { get; set; } = string.Empty;
    public string AccountMode { get; set; } = string.Empty;
    public string? KeyHash { get; set; }
    public string Status { get; set; } = "active";
    public DateTime? LastSyncAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public List<TradeRecord> Trades { get; set; } = [];
}

public sealed class TradeRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid? ConnectedAccountId { get; set; }
    public string Platform { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? ExternalTradeId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty;
    public decimal Volume { get; set; }
    public decimal? OpenPrice { get; set; }
    public decimal? ClosePrice { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>
    /// Gross realized P&amp;L before commission and swap. Net P&amp;L =
    /// RealizedPnl + COALESCE(Commission, 0) + COALESCE(Swap, 0) (Commission and Swap are stored signed).
    /// </summary>
    public decimal? RealizedPnl { get; set; }

    public decimal? Commission { get; set; }
    public decimal? Swap { get; set; }
    public string? Currency { get; set; }
    public string? RawPayload { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public DateTime? DeletedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ConnectedAccountRecord? ConnectedAccount { get; set; }
    public List<TradeFillRecord> Fills { get; set; } = [];
    public List<JournalEntryTradeRecord> EntryLinks { get; set; } = [];
}

public sealed class TradeFillRecord
{
    public Guid Id { get; set; }
    public Guid TradeId { get; set; }
    public string? ExternalFillId { get; set; }
    public string FillKind { get; set; } = string.Empty;
    public decimal Volume { get; set; }
    public decimal Price { get; set; }
    public DateTime FilledAtUtc { get; set; }

    /// <summary>
    /// Gross realized P&amp;L for this fill before commission and swap. Net = RealizedPnl + Commission + Swap (signed).
    /// </summary>
    public decimal? RealizedPnl { get; set; }

    public decimal? Commission { get; set; }
    public decimal? Swap { get; set; }
    public string? RawPayload { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public TradeRecord? Trade { get; set; }
}

public sealed class JournalEntryRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string EntryKind { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ReviewPeriod { get; set; }
    public DateTime? PeriodStartUtc { get; set; }
    public DateTime? PeriodEndUtc { get; set; }
    public short? Rating { get; set; }
    public string? Summary { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public List<JournalEntryTradeRecord> TradeLinks { get; set; } = [];
    public List<JournalNoteRecord> Notes { get; set; } = [];
    public List<JournalAttachmentRecord> Attachments { get; set; } = [];
    public List<JournalEntryTagRecord> EntryTags { get; set; } = [];
}

public sealed class JournalEntryTradeRecord
{
    public Guid JournalEntryId { get; set; }
    public Guid TradeId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public JournalEntryRecord? JournalEntry { get; set; }
    public TradeRecord? Trade { get; set; }
}

public sealed class JournalTagRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string? Color { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public List<JournalEntryTagRecord> EntryTags { get; set; } = [];
}

public sealed class JournalEntryTagRecord
{
    public Guid JournalEntryId { get; set; }
    public Guid TagId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public JournalEntryRecord? JournalEntry { get; set; }
    public JournalTagRecord? Tag { get; set; }
}

public sealed class JournalNoteRecord
{
    public Guid Id { get; set; }
    public Guid JournalEntryId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public JournalEntryRecord? JournalEntry { get; set; }
}

public sealed class JournalAttachmentRecord
{
    public Guid Id { get; set; }
    public Guid JournalEntryId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int SizeBytes { get; set; }
    public byte[] Content { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }

    public JournalEntryRecord? JournalEntry { get; set; }
}
