using MyBackend.Modules.Broker.Domain;

namespace MyBackend.Modules.Broker.Application;

public sealed record PreTradeTiltRiskDto(
    string Level, // none | caution | high
    int ConsecutiveLosses,
    double? MinutesSinceLastLoss,
    decimal? MedianLot,
    bool IsLotEscalated,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Deterministic zero-LLM pre-trade tilt check mirroring xmarkets-ai's tilt_detector.py rules.
/// </summary>
public static class TiltRiskEvaluator
{
    private const double CooldownMinutes = 20.0;
    private const decimal LotEscalationFactor = 1.5m;

    public static PreTradeTiltRiskDto Evaluate(
        IReadOnlyList<ClosedTradeSummary> closedTrades,
        DateTime nowUtc,
        decimal? proposedVolume = null)
    {
        if (closedTrades.Count == 0)
        {
            return new PreTradeTiltRiskDto("none", 0, null, null, false, Array.Empty<string>());
        }

        // Sort newest-first so trailing streak starts from the most recent close.
        var orderedDesc = closedTrades
            .OrderByDescending(t => t.ClosedAtUtc)
            .ToList();

        var consecutiveLosses = 0;
        foreach (var t in orderedDesc)
        {
            if (t.NetPnl < 0m)
            {
                consecutiveLosses++;
            }
            else
            {
                break;
            }
        }

        var lastLoss = orderedDesc.FirstOrDefault(t => t.NetPnl < 0m);
        double? minsSinceLastLoss = lastLoss is null
            ? null
            : Math.Max(0.0, Math.Round((nowUtc - lastLoss.ClosedAtUtc).TotalMinutes, 1));

        decimal? medianLot = null;
        if (orderedDesc.Count >= 3)
        {
            var lots = orderedDesc.Select(t => t.LotSize).OrderBy(v => v).ToList();
            var mid = lots.Count / 2;
            medianLot = lots.Count % 2 == 1
                ? lots[mid]
                : Math.Round((lots[mid - 1] + lots[mid]) / 2m, 4);
        }

        var isLotEscalated = proposedVolume.HasValue
            && medianLot.HasValue
            && medianLot.Value > 0m
            && proposedVolume.Value >= medianLot.Value * LotEscalationFactor;

        var inLossCooldown = minsSinceLastLoss.HasValue && minsSinceLastLoss.Value <= CooldownMinutes;
        var lastWasLoss = orderedDesc[0].NetPnl < 0m;

        var reasons = new List<string>();
        if (consecutiveLosses >= 2)
        {
            reasons.Add($"{consecutiveLosses} consecutive losing trades on this account.");
        }
        if (lastWasLoss && inLossCooldown)
        {
            reasons.Add($"Last losing trade closed {minsSinceLastLoss:0.0} min ago (within 20 min cooldown).");
        }
        if (isLotEscalated)
        {
            var ratio = Math.Round(proposedVolume!.Value / medianLot!.Value, 2);
            reasons.Add($"Proposed lot ({proposedVolume.Value:0.##}) is {ratio:0.##}× your median lot ({medianLot.Value:0.##}).");
        }

        string level;
        if (lastWasLoss && inLossCooldown && (consecutiveLosses >= 2 || isLotEscalated))
        {
            level = "high";
        }
        else if (reasons.Count > 0)
        {
            level = "caution";
        }
        else
        {
            level = "none";
        }

        return new PreTradeTiltRiskDto(
            level,
            consecutiveLosses,
            minsSinceLastLoss,
            medianLot,
            isLotEscalated,
            reasons);
    }
}
