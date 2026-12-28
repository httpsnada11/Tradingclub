namespace MyBackend.Modules.Broker.Domain;

public enum Mt5AccountType
{
    Demo = 0,
    Real = 1,
}

public enum Mt5ConnectionStatus
{
    Offline = 0,
    Stale = 1,
    Running = 2,
}

public enum TradeCommandAction
{
    MARKET_BUY = 0,
    MARKET_SELL = 1,
    BUY_LIMIT = 2,
    SELL_LIMIT = 3,
    BUY_STOP = 4,
    SELL_STOP = 5,
    MODIFY_POSITION = 6,
    CLOSE_POSITION = 7,
    CANCEL_ORDER = 8,
}

public enum TradeCommandStatus
{
    Pending = 0,
    Sent = 1,
    Executed = 2,
    Failed = 3,
    Expired = 4,
}

public sealed class Mt5Account
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Nickname { get; set; } = "MT5 Account";
    public string ApiKeyHash { get; set; } = string.Empty;
    public string ApiKeyPrefix { get; set; } = string.Empty;

    public long? AccountLogin { get; set; }
    public string? BrokerServer { get; set; }
    public Mt5AccountType AccountType { get; set; } = Mt5AccountType.Demo;
    public string Currency { get; set; } = "USD";
    public int Leverage { get; set; }

    public decimal Balance { get; set; }
    public decimal Equity { get; set; }
    public decimal Margin { get; set; }
    public decimal FreeMargin { get; set; }
    public decimal FloatingProfit { get; set; }

    public bool IsActive { get; set; }
    public bool TerminalConnected { get; set; }
    public bool TradeAllowed { get; set; }
    public decimal MaxLotSize { get; set; } = 10.0m;

    public DateTime? LastHeartbeatAtUtc { get; set; }
    public DateTime? LastSyncedDealTimeUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    public ICollection<OpenPosition> OpenPositions { get; set; } = new List<OpenPosition>();
    public ICollection<PendingOrder> PendingOrders { get; set; } = new List<PendingOrder>();
    public ICollection<SymbolQuote> SymbolQuotes { get; set; } = new List<SymbolQuote>();
    public ICollection<TradeDeal> Deals { get; set; } = new List<TradeDeal>();
    public ICollection<TradeCommand> Commands { get; set; } = new List<TradeCommand>();
}

public sealed class PendingOrder
{
    public Guid Id { get; set; }
    public Guid Mt5AccountId { get; set; }
    public long Ticket { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string OrderType { get; set; } = "BUY_LIMIT";
    public decimal Volume { get; set; }
    public decimal PriceOpen { get; set; }
    public decimal? StopLoss { get; set; }
    public decimal? TakeProfit { get; set; }
    public decimal PriceCurrent { get; set; }
    public string? Comment { get; set; }
    public DateTime PlacedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class SymbolQuote
{
    public Guid Id { get; set; }
    public Guid Mt5AccountId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public decimal Bid { get; set; }
    public decimal Ask { get; set; }
    public int SpreadPoints { get; set; }
    public int Digits { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class MarketBar
{
    public Guid Id { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Timeframe { get; set; } = "H1";
    public DateTime BarTimeUtc { get; set; }
    public decimal Open { get; set; }
    public decimal High { get; set; }
    public decimal Low { get; set; }
    public decimal Close { get; set; }
    public long Volume { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class OpenPosition
{
    public Guid Id { get; set; }
    public Guid Mt5AccountId { get; set; }
    public long Ticket { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string PositionType { get; set; } = "BUY"; // BUY | SELL
    public decimal Volume { get; set; }
    public decimal PriceOpen { get; set; }
    public decimal? StopLoss { get; set; }
    public decimal? TakeProfit { get; set; }
    public decimal PriceCurrent { get; set; }
    public decimal Swap { get; set; }
    public decimal Profit { get; set; }
    public string? Comment { get; set; }
    public DateTime OpenedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class TradeDeal
{
    public Guid Id { get; set; }
    public Guid Mt5AccountId { get; set; }
    public long DealTicket { get; set; }
    public long OrderTicket { get; set; }
    public long PositionId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string DealType { get; set; } = "BUY"; // BUY | SELL | BALANCE | etc.
    public string EntryType { get; set; } = "IN"; // IN | OUT | INOUT | OUT_BY
    public decimal Volume { get; set; }
    public decimal Price { get; set; }
    public decimal Commission { get; set; }
    public decimal Swap { get; set; }
    public decimal Profit { get; set; }
    public decimal Fee { get; set; }
    public decimal? StopLoss { get; set; }
    public decimal? TakeProfit { get; set; }
    public string? Comment { get; set; }
    public DateTime DealTimeUtc { get; set; }
    public DateTime SyncedAtUtc { get; set; }
}

public sealed class TradeCommand
{
    public Guid Id { get; set; }
    public string ClientOrderId { get; set; } = string.Empty;
    public Guid Mt5AccountId { get; set; }
    public string UserId { get; set; } = string.Empty;

    public TradeCommandAction Action { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public decimal? Volume { get; set; }
    public decimal? Price { get; set; }
    public decimal? StopLoss { get; set; }
    public decimal? TakeProfit { get; set; }
    public long? TargetTicket { get; set; }
    public string? Comment { get; set; }

    public TradeCommandStatus Status { get; set; } = TradeCommandStatus.Pending;
    public int? Mt5Retcode { get; set; }
    public long? Mt5Ticket { get; set; }
    public decimal? ExecutedPrice { get; set; }
    public string? ErrorMessage { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
