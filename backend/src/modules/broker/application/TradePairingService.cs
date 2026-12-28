using MyBackend.Modules.Broker.Domain;

namespace MyBackend.Modules.Broker.Application;

public sealed record ClosedTradeSummary(
    string TradeId,
    long PositionId,
    string Symbol,
    string Direction, // LONG | SHORT
    DateTime OpenedAtUtc,
    DateTime ClosedAtUtc,
    decimal LotSize,
    decimal EntryPrice,
    decimal ExitPrice,
    decimal NetPnl,
    decimal? PlannedRiskAmount,
    double RMultiple,
    bool HadStopLoss,
    string? Comment);

/// <summary>
/// Deterministically pairs MT5 IN/OUT deals by PositionId into closed round-trip trades
/// matching xmarkets-ai's NormalizedTrade Pydantic contract verbatim.
/// </summary>
public static class TradePairingService
{
    public static IReadOnlyList<ClosedTradeSummary> PairClosedTrades(IEnumerable<TradeDeal> deals)
    {
        var tradingDeals = deals
            .Where(d =>
                !string.IsNullOrWhiteSpace(d.Symbol)
                && (string.Equals(d.DealType, "BUY", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.DealType, "SELL", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var grouped = tradingDeals
            .GroupBy(d => d.PositionId > 0 ? d.PositionId : d.DealTicket)
            .OrderByDescending(g => g.Max(d => d.DealTimeUtc));

        var result = new List<ClosedTradeSummary>();
        foreach (var group in grouped)
        {
            var ordered = group.OrderBy(d => d.DealTimeUtc).ThenBy(d => d.DealTicket).ToList();
            var exitDeals = ordered
                .Where(d =>
                    string.Equals(d.EntryType, "OUT", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.EntryType, "OUT_BY", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.EntryType, "INOUT", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (exitDeals.Count == 0)
            {
                // Still open or entry-only deal.
                continue;
            }

            var entryDeal = ordered.FirstOrDefault(d =>
                string.Equals(d.EntryType, "IN", StringComparison.OrdinalIgnoreCase)) ?? ordered[0];
            var lastExit = exitDeals[^1];

            // Position direction comes from the opening deal; fallback to inverse of closing deal.
            var direction = string.Equals(entryDeal.EntryType, "IN", StringComparison.OrdinalIgnoreCase)
                ? (string.Equals(entryDeal.DealType, "BUY", StringComparison.OrdinalIgnoreCase) ? "LONG" : "SHORT")
                : (string.Equals(lastExit.DealType, "SELL", StringComparison.OrdinalIgnoreCase) ? "LONG" : "SHORT");

            var lotSize = Math.Round(exitDeals.Sum(d => d.Volume), 4, MidpointRounding.AwayFromZero);
            var netPnl = Math.Round(
                ordered.Sum(d => d.Profit + d.Commission + d.Swap + d.Fee),
                2,
                MidpointRounding.AwayFromZero);

            var sl = entryDeal.StopLoss ?? lastExit.StopLoss;
            var hadStopLoss = sl.HasValue && sl.Value > 0m;

            decimal? plannedRisk = null;
            double rMultiple = 0.0;
            if (hadStopLoss && entryDeal.Price > 0m && lotSize > 0m)
            {
                var priceDiff = Math.Abs(lastExit.Price - entryDeal.Price);
                var slDist = Math.Abs(entryDeal.Price - sl!.Value);
                if (slDist > 0m)
                {
                    var rawR = (double)(priceDiff / slDist);
                    rMultiple = Math.Round(netPnl >= 0m ? rawR : -rawR, 2);
                }
            }

            result.Add(new ClosedTradeSummary(
                TradeId: $"pos-{group.Key}",
                PositionId: group.Key,
                Symbol: lastExit.Symbol,
                Direction: direction,
                OpenedAtUtc: DateTime.SpecifyKind(entryDeal.DealTimeUtc, DateTimeKind.Utc),
                ClosedAtUtc: DateTime.SpecifyKind(lastExit.DealTimeUtc, DateTimeKind.Utc),
                LotSize: lotSize,
                EntryPrice: entryDeal.Price,
                ExitPrice: lastExit.Price,
                NetPnl: netPnl,
                PlannedRiskAmount: plannedRisk,
                RMultiple: rMultiple,
                HadStopLoss: hadStopLoss,
                Comment: lastExit.Comment ?? entryDeal.Comment));
        }

        return result;
    }
}
