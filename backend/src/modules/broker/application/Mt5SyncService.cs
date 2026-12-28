using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Domain;

namespace MyBackend.Modules.Broker.Application;

public sealed record SyncPositionDto(
    long Ticket,
    string Symbol,
    string Type,
    decimal Volume,
    decimal PriceOpen,
    decimal? Sl,
    decimal? Tp,
    decimal PriceCurrent,
    decimal Swap,
    decimal Profit,
    string? Comment,
    DateTimeOffset OpenTimeUtc);

public sealed record SyncDealDto(
    long Ticket,
    long Order,
    long PositionId,
    string Symbol,
    string Type,
    string Entry,
    decimal Volume,
    decimal Price,
    decimal Commission,
    decimal Swap,
    decimal Profit,
    decimal Fee,
    decimal? Sl,
    decimal? Tp,
    string? Comment,
    DateTimeOffset TimeUtc);

public sealed record SyncPendingOrderDto(
    long Ticket,
    string Symbol,
    string Type,
    decimal Volume,
    decimal PriceOpen,
    decimal? Sl,
    decimal? Tp,
    decimal PriceCurrent,
    string? Comment,
    DateTimeOffset PlacedAtUtc);

public sealed record SyncQuoteDto(
    string Symbol,
    decimal Bid,
    decimal Ask,
    int SpreadPoints,
    int Digits);

public sealed record SyncBarDto(
    string Symbol,
    string Timeframe,
    DateTimeOffset BarTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

public sealed record Mt5SyncPayload(
    long Login,
    string? BrokerServer,
    string? AccountType,
    string? Currency,
    int Leverage,
    decimal Balance,
    decimal Equity,
    decimal Margin,
    decimal FreeMargin,
    decimal FloatingProfit,
    bool TerminalConnected,
    bool TradeAllowed,
    IReadOnlyList<SyncPositionDto>? OpenPositions,
    IReadOnlyList<SyncDealDto>? Deals,
    IReadOnlyList<SyncPendingOrderDto>? PendingOrders = null,
    IReadOnlyList<SyncQuoteDto>? Quotes = null,
    IReadOnlyList<SyncBarDto>? Bars = null);

public sealed record Mt5SyncResponse(
    bool Ok,
    DateTime ServerTimeUtc,
    DateTime? LastSyncedDealTimeUtc,
    int PositionsSynced,
    int DealsInserted,
    int PendingOrdersSynced = 0,
    int QuotesSynced = 0,
    int BarsSynced = 0);

public sealed class Mt5SyncService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public Mt5SyncService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Mt5SyncResponse> SyncAsync(
        Mt5Account account,
        Mt5SyncPayload payload,
        CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        account.AccountLogin = payload.Login;
        account.BrokerServer = string.IsNullOrWhiteSpace(payload.BrokerServer)
            ? account.BrokerServer
            : payload.BrokerServer.Trim()[..Math.Min(payload.BrokerServer.Trim().Length, 120)];
        account.AccountType = string.Equals(payload.AccountType, "Real", StringComparison.OrdinalIgnoreCase)
            ? Mt5AccountType.Real
            : Mt5AccountType.Demo;
        if (!string.IsNullOrWhiteSpace(payload.Currency))
        {
            account.Currency = payload.Currency.Trim().ToUpperInvariant()[..Math.Min(payload.Currency.Trim().Length, 12)];
        }
        account.Leverage = Math.Max(0, payload.Leverage);
        account.Balance = payload.Balance;
        account.Equity = payload.Equity;
        account.Margin = payload.Margin;
        account.FreeMargin = payload.FreeMargin;
        account.FloatingProfit = payload.FloatingProfit;
        account.TerminalConnected = payload.TerminalConnected;
        account.TradeAllowed = payload.TradeAllowed;
        account.LastHeartbeatAtUtc = now;

        // Atomic upsert & prune of open positions snapshot.
        var incomingPositions = payload.OpenPositions ?? Array.Empty<SyncPositionDto>();
        var existingPositions = await _db.Mt5OpenPositions
            .Where(p => p.Mt5AccountId == account.Id)
            .ToListAsync(ct);

        var incomingByTicket = incomingPositions
            .Where(p => p.Ticket > 0)
            .GroupBy(p => p.Ticket)
            .ToDictionary(g => g.Key, g => g.Last());

        foreach (var existing in existingPositions)
        {
            if (!incomingByTicket.TryGetValue(existing.Ticket, out var upd))
            {
                _db.Mt5OpenPositions.Remove(existing);
                continue;
            }
            existing.Symbol = upd.Symbol.Trim().ToUpperInvariant();
            existing.PositionType = upd.Type.Trim().ToUpperInvariant();
            existing.Volume = upd.Volume;
            existing.PriceOpen = upd.PriceOpen;
            existing.StopLoss = upd.Sl is > 0m ? upd.Sl : null;
            existing.TakeProfit = upd.Tp is > 0m ? upd.Tp : null;
            existing.PriceCurrent = upd.PriceCurrent;
            existing.Swap = upd.Swap;
            existing.Profit = upd.Profit;
            existing.Comment = upd.Comment?.Trim()[..Math.Min(upd.Comment.Trim().Length, 200)];
            existing.OpenedAtUtc = upd.OpenTimeUtc.UtcDateTime;
            existing.UpdatedAtUtc = now;
            incomingByTicket.Remove(existing.Ticket);
        }

        foreach (var added in incomingByTicket.Values)
        {
            _db.Mt5OpenPositions.Add(new OpenPosition
            {
                Id = Guid.NewGuid(),
                Mt5AccountId = account.Id,
                Ticket = added.Ticket,
                Symbol = added.Symbol.Trim().ToUpperInvariant(),
                PositionType = added.Type.Trim().ToUpperInvariant(),
                Volume = added.Volume,
                PriceOpen = added.PriceOpen,
                StopLoss = added.Sl is > 0m ? added.Sl : null,
                TakeProfit = added.Tp is > 0m ? added.Tp : null,
                PriceCurrent = added.PriceCurrent,
                Swap = added.Swap,
                Profit = added.Profit,
                Comment = added.Comment?.Trim()[..Math.Min(added.Comment.Trim().Length, 200)],
                OpenedAtUtc = added.OpenTimeUtc.UtcDateTime,
                UpdatedAtUtc = now,
            });
        }

        // Idempotent deal insertion keyed on (Mt5AccountId, DealTicket).
        var dealsInserted = 0;
        var incomingDeals = (payload.Deals ?? Array.Empty<SyncDealDto>())
            .Where(d => d.Ticket > 0)
            .GroupBy(d => d.Ticket)
            .Select(g => g.Last())
            .ToList();

        if (incomingDeals.Count > 0)
        {
            var ticketSet = incomingDeals.Select(d => d.Ticket).ToList();
            var existingTickets = (await _db.Mt5TradeDeals
                .AsNoTracking()
                .Where(d => d.Mt5AccountId == account.Id && ticketSet.Contains(d.DealTicket))
                .Select(d => d.DealTicket)
                .ToListAsync(ct))
                .ToHashSet();

            DateTime? maxDealTime = account.LastSyncedDealTimeUtc;
            foreach (var deal in incomingDeals)
            {
                var dealUtc = deal.TimeUtc.UtcDateTime;
                if (maxDealTime is null || dealUtc > maxDealTime.Value)
                {
                    maxDealTime = dealUtc;
                }

                if (existingTickets.Contains(deal.Ticket))
                {
                    continue;
                }

                _db.Mt5TradeDeals.Add(new TradeDeal
                {
                    Id = Guid.NewGuid(),
                    Mt5AccountId = account.Id,
                    DealTicket = deal.Ticket,
                    OrderTicket = deal.Order,
                    PositionId = deal.PositionId,
                    Symbol = (deal.Symbol ?? string.Empty).Trim().ToUpperInvariant(),
                    DealType = (deal.Type ?? string.Empty).Trim().ToUpperInvariant(),
                    EntryType = (deal.Entry ?? string.Empty).Trim().ToUpperInvariant(),
                    Volume = deal.Volume,
                    Price = deal.Price,
                    Commission = deal.Commission,
                    Swap = deal.Swap,
                    Profit = deal.Profit,
                    Fee = deal.Fee,
                    StopLoss = deal.Sl is > 0m ? deal.Sl : null,
                    TakeProfit = deal.Tp is > 0m ? deal.Tp : null,
                    Comment = deal.Comment?.Trim()[..Math.Min(deal.Comment.Trim().Length, 200)],
                    DealTimeUtc = dealUtc,
                    SyncedAtUtc = now,
                });
                dealsInserted++;
            }

            account.LastSyncedDealTimeUtc = maxDealTime;
        }

        // Atomic upsert & prune of pending orders only when provided by the EA.
        var pendingOrdersSynced = 0;
        if (payload.PendingOrders is not null)
        {
            pendingOrdersSynced = payload.PendingOrders.Count;
            var existingOrders = await _db.Mt5PendingOrders
                .Where(o => o.Mt5AccountId == account.Id)
                .ToListAsync(ct);

            var ordersByTicket = payload.PendingOrders
                .Where(o => o.Ticket > 0)
                .GroupBy(o => o.Ticket)
                .ToDictionary(g => g.Key, g => g.Last());

            foreach (var existing in existingOrders)
            {
                if (!ordersByTicket.TryGetValue(existing.Ticket, out var upd))
                {
                    _db.Mt5PendingOrders.Remove(existing);
                    continue;
                }
                existing.Symbol = upd.Symbol.Trim().ToUpperInvariant();
                existing.OrderType = upd.Type.Trim().ToUpperInvariant();
                existing.Volume = upd.Volume;
                existing.PriceOpen = upd.PriceOpen;
                existing.StopLoss = upd.Sl is > 0m ? upd.Sl : null;
                existing.TakeProfit = upd.Tp is > 0m ? upd.Tp : null;
                existing.PriceCurrent = upd.PriceCurrent;
                existing.Comment = upd.Comment?.Trim()[..Math.Min(upd.Comment.Trim().Length, 200)];
                existing.PlacedAtUtc = upd.PlacedAtUtc.UtcDateTime;
                existing.UpdatedAtUtc = now;
                ordersByTicket.Remove(existing.Ticket);
            }

            foreach (var added in ordersByTicket.Values)
            {
                _db.Mt5PendingOrders.Add(new PendingOrder
                {
                    Id = Guid.NewGuid(),
                    Mt5AccountId = account.Id,
                    Ticket = added.Ticket,
                    Symbol = added.Symbol.Trim().ToUpperInvariant(),
                    OrderType = added.Type.Trim().ToUpperInvariant(),
                    Volume = added.Volume,
                    PriceOpen = added.PriceOpen,
                    StopLoss = added.Sl is > 0m ? added.Sl : null,
                    TakeProfit = added.Tp is > 0m ? added.Tp : null,
                    PriceCurrent = added.PriceCurrent,
                    Comment = added.Comment?.Trim()[..Math.Min(added.Comment.Trim().Length, 200)],
                    PlacedAtUtc = added.PlacedAtUtc.UtcDateTime,
                    UpdatedAtUtc = now,
                });
            }
        }

        // Upsert latest live Bid/Ask quotes for the account's watchlist & open symbols.
        var quotesSynced = 0;
        if (payload.Quotes is { Count: > 0 })
        {
            var incomingQuotes = payload.Quotes
                .Where(q => !string.IsNullOrWhiteSpace(q.Symbol) && q.Bid > 0m && q.Ask > 0m)
                .GroupBy(q => q.Symbol.Trim().ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.Last());

            if (incomingQuotes.Count > 0)
            {
                var symbols = incomingQuotes.Keys.ToList();
                var existingQuotes = await _db.Mt5SymbolQuotes
                    .Where(q => q.Mt5AccountId == account.Id && symbols.Contains(q.Symbol))
                    .ToListAsync(ct);

                foreach (var existing in existingQuotes)
                {
                    var upd = incomingQuotes[existing.Symbol];
                    existing.Bid = upd.Bid;
                    existing.Ask = upd.Ask;
                    existing.SpreadPoints = Math.Max(0, upd.SpreadPoints);
                    existing.Digits = Math.Clamp(upd.Digits, 0, 8);
                    existing.UpdatedAtUtc = now;
                    incomingQuotes.Remove(existing.Symbol);
                    quotesSynced++;
                }

                foreach (var (sym, added) in incomingQuotes)
                {
                    _db.Mt5SymbolQuotes.Add(new SymbolQuote
                    {
                        Id = Guid.NewGuid(),
                        Mt5AccountId = account.Id,
                        Symbol = sym[..Math.Min(sym.Length, 32)],
                        Bid = added.Bid,
                        Ask = added.Ask,
                        SpreadPoints = Math.Max(0, added.SpreadPoints),
                        Digits = Math.Clamp(added.Digits, 0, 8),
                        UpdatedAtUtc = now,
                    });
                    quotesSynced++;
                }
            }
        }

        // Upsert real OHLCV market bars pushed from MT5 CopyRates (bounded to 600 bars per sync).
        var barsSynced = 0;
        if (payload.Bars is { Count: > 0 })
        {
            var validBars = payload.Bars
                .Where(b => !string.IsNullOrWhiteSpace(b.Symbol)
                    && !string.IsNullOrWhiteSpace(b.Timeframe)
                    && b.Open > 0m
                    && b.High >= b.Low)
                .Take(600)
                .Select(b => new
                {
                    Symbol = b.Symbol.Trim().ToUpperInvariant()[..Math.Min(b.Symbol.Trim().Length, 32)],
                    Timeframe = b.Timeframe.Trim().ToUpperInvariant()[..Math.Min(b.Timeframe.Trim().Length, 8)],
                    BarTimeUtc = b.BarTimeUtc.UtcDateTime,
                    b.Open,
                    b.High,
                    b.Low,
                    b.Close,
                    Volume = Math.Max(0L, b.Volume),
                })
                .GroupBy(b => (b.Symbol, b.Timeframe, b.BarTimeUtc))
                .ToDictionary(g => g.Key, g => g.Last());

            if (validBars.Count > 0)
            {
                var barSymbols = validBars.Keys.Select(k => k.Symbol).Distinct().ToList();
                var barTimeframes = validBars.Keys.Select(k => k.Timeframe).Distinct().ToList();
                var minTime = validBars.Keys.Min(k => k.BarTimeUtc);
                var maxTime = validBars.Keys.Max(k => k.BarTimeUtc);

                var existingBars = await _db.Mt5MarketBars
                    .Where(b =>
                        barSymbols.Contains(b.Symbol)
                        && barTimeframes.Contains(b.Timeframe)
                        && b.BarTimeUtc >= minTime
                        && b.BarTimeUtc <= maxTime)
                    .ToListAsync(ct);

                foreach (var existing in existingBars)
                {
                    var key = (existing.Symbol, existing.Timeframe, existing.BarTimeUtc);
                    if (!validBars.TryGetValue(key, out var upd))
                    {
                        continue;
                    }
                    existing.Open = upd.Open;
                    existing.High = upd.High;
                    existing.Low = upd.Low;
                    existing.Close = upd.Close;
                    existing.Volume = upd.Volume;
                    existing.UpdatedAtUtc = now;
                    validBars.Remove(key);
                    barsSynced++;
                }

                foreach (var added in validBars.Values)
                {
                    _db.Mt5MarketBars.Add(new MarketBar
                    {
                        Id = Guid.NewGuid(),
                        Symbol = added.Symbol,
                        Timeframe = added.Timeframe,
                        BarTimeUtc = added.BarTimeUtc,
                        Open = added.Open,
                        High = added.High,
                        Low = added.Low,
                        Close = added.Close,
                        Volume = added.Volume,
                        UpdatedAtUtc = now,
                    });
                    barsSynced++;
                }
            }
        }

        await _db.SaveChangesAsync(ct);

        return new Mt5SyncResponse(
            Ok: true,
            ServerTimeUtc: now,
            LastSyncedDealTimeUtc: account.LastSyncedDealTimeUtc,
            PositionsSynced: incomingPositions.Count,
            DealsInserted: dealsInserted,
            PendingOrdersSynced: pendingOrdersSynced,
            QuotesSynced: quotesSynced,
            BarsSynced: barsSynced);
    }
}
