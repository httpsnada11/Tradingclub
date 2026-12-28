using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Contracts;
using MyBackend.Modules.Broker.Infrastructure;

namespace MyBackend.Modules.Broker.Application;

public sealed class BrokerAccountQuery : IBrokerAccountQuery
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public BrokerAccountQuery(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<ActiveBrokerSummary?> GetActiveForUserAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var active = await _db.Mt5Accounts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsActive && a.RevokedAtUtc == null)
            .FirstOrDefaultAsync(cancellationToken);

        if (active is null)
        {
            return null;
        }

        var status = Mt5AccountStatusCalculator.Compute(active.LastHeartbeatAtUtc, _clock.GetUtcNow().UtcDateTime);
        return new ActiveBrokerSummary(
            active.Id,
            active.AccountLogin,
            active.BrokerServer,
            active.AccountType.ToString(),
            Mt5AccountStatusCalculator.ToWire(status),
            active.TradeAllowed,
            active.Balance,
            active.Equity,
            active.Currency,
            active.LastHeartbeatAtUtc);
    }
}
