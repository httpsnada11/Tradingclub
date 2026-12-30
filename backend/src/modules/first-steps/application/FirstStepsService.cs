using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Contracts;
using MyBackend.Modules.FirstSteps.Infrastructure;

namespace MyBackend.Modules.FirstSteps.Application;

public sealed record OnboardingStepDefinition(
    string Id,
    int Order,
    string Title,
    string Description,
    string Route,
    bool IsAutoTracked);

public sealed record OnboardingStepDto(
    string Id,
    int Order,
    string Title,
    string Description,
    string Route,
    bool IsAutoTracked,
    bool Completed,
    DateTime? CompletedAtUtc);

public sealed record FirstStepsSummaryDto(
    int CompletedCount,
    int TotalCount,
    int ProgressPercent,
    IReadOnlyList<OnboardingStepDto> Steps);

public interface IFirstStepsService
{
    Task<FirstStepsSummaryDto> GetForUserAsync(string userId, CancellationToken cancellationToken);

    Task<(bool Found, bool AutoTracked, FirstStepsSummaryDto? Summary)> AcknowledgeStepAsync(
        string userId,
        string stepId,
        CancellationToken cancellationToken);
}

public sealed class FirstStepsService : IFirstStepsService
{
    public static readonly IReadOnlyList<OnboardingStepDefinition> Definitions =
    [
        new(
            "verify_email",
            1,
            "Verify your email address",
            "Confirm your TradingClub account email to secure your workspace.",
            "/dashboard",
            IsAutoTracked: true),
        new(
            "connect_mt5",
            2,
            "Generate a key and pair MT5",
            "Create a scoped tc_mt5_ key and attach TradingClubBridge to any MT5 chart.",
            "/connect-mt5",
            IsAutoTracked: true),
        new(
            "mt5_live_sync",
            3,
            "Confirm live MT5 sync",
            "Wait until your terminal reports Running status with live quotes and bars.",
            "/broker",
            IsAutoTracked: true),
        new(
            "review_calendar",
            4,
            "Check today's economic calendar",
            "Spot high-impact macro releases before placing orders.",
            "/calendar",
            IsAutoTracked: false),
        new(
            "review_journal_rules",
            5,
            "Review your journal and risk limits",
            "Check closed-trade KPIs, stop-loss discipline, and pre-trade tilt warnings.",
            "/journal",
            IsAutoTracked: false),
        new(
            "explore_strategies",
            6,
            "Browse canonical instruments",
            "Verify your broker symbols resolve cleanly in Strategies & Scanners.",
            "/strategies-scanners",
            IsAutoTracked: false),
    ];

    private readonly AppDbContext _db;
    private readonly IBrokerAccountQuery _brokerQuery;

    public FirstStepsService(AppDbContext db, IBrokerAccountQuery brokerQuery)
    {
        _db = db;
        _brokerQuery = brokerQuery;
    }

    public async Task<FirstStepsSummaryDto> GetForUserAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.IsEmailVerified, u.UpdatedAt })
            .FirstOrDefaultAsync(cancellationToken);

        var activeBroker = await _brokerQuery.GetActiveForUserAsync(userId, cancellationToken);

        var acknowledged = await _db.Set<FirstStepsProgressRecord>()
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.StepId, p => p.CompletedAtUtc, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var steps = new List<OnboardingStepDto>(Definitions.Count);
        foreach (var def in Definitions)
        {
            var (completed, completedAt) = def.Id switch
            {
                "verify_email" => (user?.IsEmailVerified == true, user?.IsEmailVerified == true ? user.UpdatedAt : null),
                "connect_mt5" => (
                    activeBroker is not null
                        && (activeBroker.AccountLogin is not null || activeBroker.LastHeartbeatAtUtc is not null),
                    activeBroker?.LastHeartbeatAtUtc),
                "mt5_live_sync" => (
                    activeBroker is not null
                        && string.Equals(activeBroker.ConnectionStatus, "Running", StringComparison.OrdinalIgnoreCase),
                    activeBroker?.LastHeartbeatAtUtc),
                _ => acknowledged.TryGetValue(def.Id, out var ts) ? (true, (DateTime?)ts) : (false, null),
            };

            steps.Add(new OnboardingStepDto(
                def.Id,
                def.Order,
                def.Title,
                def.Description,
                def.Route,
                def.IsAutoTracked,
                completed,
                completedAt));
        }

        var completedCount = steps.Count(s => s.Completed);
        var total = steps.Count;
        var pct = total == 0 ? 0 : (int)Math.Round(completedCount * 100.0 / total, MidpointRounding.AwayFromZero);

        return new FirstStepsSummaryDto(completedCount, total, pct, steps);
    }

    public async Task<(bool Found, bool AutoTracked, FirstStepsSummaryDto? Summary)> AcknowledgeStepAsync(
        string userId,
        string stepId,
        CancellationToken cancellationToken)
    {
        var normalized = (stepId ?? string.Empty).Trim().ToLowerInvariant();
        var definition = Definitions.FirstOrDefault(d => string.Equals(d.Id, normalized, StringComparison.OrdinalIgnoreCase));
        if (definition is null)
        {
            return (false, false, null);
        }

        if (definition.IsAutoTracked)
        {
            return (true, true, null);
        }

        var exists = await _db.Set<FirstStepsProgressRecord>()
            .AnyAsync(p => p.UserId == userId && p.StepId == definition.Id, cancellationToken);

        if (!exists)
        {
            _db.Set<FirstStepsProgressRecord>().Add(new FirstStepsProgressRecord
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                StepId = definition.Id,
                CompletedAtUtc = DateTime.UtcNow,
            });
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Concurrent duplicate acknowledge: verify the row exists and treat as idempotent.
                _db.ChangeTracker.Clear();
                var persisted = await _db.Set<FirstStepsProgressRecord>()
                    .AsNoTracking()
                    .AnyAsync(p => p.UserId == userId && p.StepId == definition.Id, cancellationToken);
                if (!persisted)
                {
                    throw;
                }
            }
        }

        var summary = await GetForUserAsync(userId, cancellationToken);
        return (true, false, summary);
    }
}
