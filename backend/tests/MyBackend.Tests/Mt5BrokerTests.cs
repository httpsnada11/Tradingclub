using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.Broker.Application;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Shared.Audit;
using Xunit;

namespace MyBackend.Tests;

public sealed class Mt5BrokerTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Current;
    }

    private static AppDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"mt5-tests-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(opts);
    }

    [Fact]
    public async Task Tenant_isolation_blocks_cross_user_access_switch_and_trading()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var audit = new InMemoryAuditLog(clock);
        var accounts = new Mt5AccountService(db, clock, audit);
        var sync = new Mt5SyncService(db, clock);
        var commands = new TradeCommandService(db, clock, audit);

        var slotA = await accounts.CreatePairingSlotAsync("user-a", "A Demo", "http://localhost:5280", CancellationToken.None);
        var entityA = await db.Mt5Accounts.FindAsync(slotA.Account.Id);
        await sync.SyncAsync(entityA!, new Mt5SyncPayload(1001, "MetaQuotes-Demo", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, null, null), CancellationToken.None);

        Assert.Empty(await accounts.ListForUserAsync("user-b", CancellationToken.None));
        Assert.Null(await accounts.ActivateAsync("user-b", slotA.Account.Id, CancellationToken.None));
        Assert.Null(await accounts.GetOverviewAsync("user-b", slotA.Account.Id, CancellationToken.None));
        Assert.False(await accounts.DisconnectAsync("user-b", slotA.Account.Id, CancellationToken.None));

        var orderAttempt = await commands.CreateCommandAsync(
            "user-b",
            slotA.Account.Id,
            new PlaceOrderRequest("idem-cross-user", "MARKET_BUY", "XAUUSD", 0.1m, null, null, null, null, null),
            CancellationToken.None);
        Assert.False(orderAttempt.Ok);
        Assert.Equal(404, orderAttempt.StatusCode);
    }

    [Fact]
    public async Task Api_key_is_hashed_rotated_and_revoked_cleanly()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var accounts = new Mt5AccountService(db, clock, new InMemoryAuditLog(clock));

        var created = await accounts.CreatePairingSlotAsync("user-1", "Key Test", "http://localhost:5280", CancellationToken.None);
        Assert.StartsWith(Mt5ApiKeyHelper.KeyPrefixToken, created.ApiKey);

        var stored = await db.Mt5Accounts.FindAsync(created.Account.Id);
        Assert.NotNull(stored);
        Assert.NotEqual(created.ApiKey, stored!.ApiKeyHash);
        Assert.True(Mt5ApiKeyHelper.FixedTimeHashEquals(stored.ApiKeyHash, Mt5ApiKeyHelper.HashKey(created.ApiKey)));

        var oldHash = stored.ApiKeyHash;
        var (_, rotatedRaw) = await accounts.UpdateAsync("user-1", created.Account.Id, null, null, rotateKey: true, CancellationToken.None);
        Assert.NotNull(rotatedRaw);
        Assert.NotEqual(oldHash, stored.ApiKeyHash);
        Assert.True(Mt5ApiKeyHelper.FixedTimeHashEquals(stored.ApiKeyHash, Mt5ApiKeyHelper.HashKey(rotatedRaw!)));

        Assert.True(await accounts.DisconnectAsync("user-1", created.Account.Id, CancellationToken.None));
        Assert.NotNull(stored.RevokedAtUtc);
        Assert.False(Mt5ApiKeyHelper.FixedTimeHashEquals(stored.ApiKeyHash, Mt5ApiKeyHelper.HashKey(rotatedRaw!)));
    }

    [Fact]
    public async Task Repeated_sync_deduplicates_deals_prunes_closed_positions_and_pairs_trades()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var accounts = new Mt5AccountService(db, clock, new InMemoryAuditLog(clock));
        var sync = new Mt5SyncService(db, clock);

        var slot = await accounts.CreatePairingSlotAsync("user-1", "Sync Test", "http://localhost:5280", CancellationToken.None);
        var entity = await db.Mt5Accounts.FindAsync(slot.Account.Id);

        var dealIn = new SyncDealDto(5001, 6001, 7001, "XAUUSD", "BUY", "IN", 0.5m, 2600m, -2.5m, 0m, 0m, 0m, 2590m, 2620m, "in", BaseNow.AddHours(-2));
        var dealOut = new SyncDealDto(5002, 6002, 7001, "XAUUSD", "SELL", "OUT", 0.5m, 2610m, -2.5m, -1.0m, 500m, 0m, 2590m, 2620m, "out", BaseNow.AddHours(-1));
        var pos1 = new SyncPositionDto(8001, "EURUSD", "BUY", 0.1m, 1.08m, 1.075m, 1.09m, 1.082m, 0m, 20m, "open", BaseNow.AddMinutes(-30));

        var first = await sync.SyncAsync(entity!, new Mt5SyncPayload(1234, "Broker", "Demo", "USD", 100, 10000m, 10020m, 100m, 9920m, 20m, true, true, [pos1], [dealIn, dealOut]), CancellationToken.None);
        Assert.Equal(2, first.DealsInserted);
        Assert.Single(await db.Mt5OpenPositions.ToListAsync());

        // Repeat exact same deals and drop open position -> 0 duplicate deals, open position pruned!
        var second = await sync.SyncAsync(entity!, new Mt5SyncPayload(1234, "Broker", "Demo", "USD", 100, 10500m, 10500m, 0m, 10500m, 0m, true, true, [], [dealIn, dealOut]), CancellationToken.None);
        Assert.Equal(0, second.DealsInserted);
        Assert.Empty(await db.Mt5OpenPositions.ToListAsync());

        var overview = await accounts.GetOverviewAsync("user-1", slot.Account.Id, CancellationToken.None);
        Assert.NotNull(overview);
        var trade = Assert.Single(overview!.ClosedTrades);
        Assert.Equal("LONG", trade.Direction);
        Assert.Equal(494.00m, trade.NetPnl); // 500 - 2.5 - 2.5 - 1.0
        Assert.True(trade.HadStopLoss);
    }

    [Fact]
    public async Task Trade_command_enforces_idempotency_single_claim_expiry_and_late_fill()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var audit = new InMemoryAuditLog(clock);
        var accounts = new Mt5AccountService(db, clock, audit);
        var sync = new Mt5SyncService(db, clock);
        var commands = new TradeCommandService(db, clock, audit);

        var slot = await accounts.CreatePairingSlotAsync("user-1", "Cmd Test", "http://localhost:5280", CancellationToken.None);
        var entity = await db.Mt5Accounts.FindAsync(slot.Account.Id);
        await sync.SyncAsync(entity!, new Mt5SyncPayload(777, "DemoSrv", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, [], []), CancellationToken.None);

        var req = new PlaceOrderRequest("client-order-1", "MARKET_BUY", "XAUUSD", 0.2m, null, null, null, null, "test");
        var created = await commands.CreateCommandAsync("user-1", slot.Account.Id, req, CancellationToken.None);
        Assert.True(created.Ok);
        Assert.Equal(202, created.StatusCode);

        // Idempotent duplicate returns same command.
        var dup = await commands.CreateCommandAsync("user-1", slot.Account.Id, req, CancellationToken.None);
        Assert.True(dup.Ok);
        Assert.Equal(200, dup.StatusCode);
        Assert.Equal(created.Command!.Id, dup.Command!.Id);

        // First poll claims as Sent; second poll gets empty list.
        var claim1 = await commands.ClaimPendingForAccountAsync(slot.Account.Id, CancellationToken.None);
        Assert.Single(claim1);
        var claim2 = await commands.ClaimPendingForAccountAsync(slot.Account.Id, CancellationToken.None);
        Assert.Empty(claim2);

        // Advance past 15s market TTL -> expires; then late real fill still records Executed honestly.
        clock.Current = BaseNow.AddSeconds(20);
        Assert.Equal(1, await commands.ExpireOverdueAsync(CancellationToken.None));
        var lateFill = await commands.RecordResultAsync(
            slot.Account.Id,
            created.Command.Id,
            new CommandResultPayload(true, 10009, 999111, 2650.25m, null),
            CancellationToken.None);
        Assert.Equal(TradeCommandStatus.Executed, lateFill!.Status);
        Assert.Equal(999111, lateFill.Mt5Ticket);
        Assert.Equal(2650.25m, lateFill.ExecutedPrice);
    }

    [Fact]
    public async Task Real_account_requires_confirmLive_and_enforces_max_lot_cap()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var audit = new InMemoryAuditLog(clock);
        var accounts = new Mt5AccountService(db, clock, audit);
        var sync = new Mt5SyncService(db, clock);
        var commands = new TradeCommandService(db, clock, audit);

        var slot = await accounts.CreatePairingSlotAsync("user-1", "Live", "http://localhost:5280", CancellationToken.None);
        var entity = await db.Mt5Accounts.FindAsync(slot.Account.Id);
        await sync.SyncAsync(entity!, new Mt5SyncPayload(888, "LiveSrv", "Real", "USD", 100, 5000m, 5000m, 0m, 5000m, 0m, true, true, [], []), CancellationToken.None);

        var noConfirm = await commands.CreateCommandAsync(
            "user-1",
            slot.Account.Id,
            new PlaceOrderRequest("live-1", "MARKET_BUY", "EURUSD", 0.1m, null, null, null, null, null, ConfirmLive: false),
            CancellationToken.None);
        Assert.False(noConfirm.Ok);
        Assert.Equal("LIVE_CONFIRMATION_REQUIRED", noConfirm.ErrorCode);

        var tooBig = await commands.CreateCommandAsync(
            "user-1",
            slot.Account.Id,
            new PlaceOrderRequest("live-2", "MARKET_BUY", "EURUSD", 25.0m, null, null, null, null, null, ConfirmLive: true),
            CancellationToken.None);
        Assert.False(tooBig.Ok);
        Assert.Equal("VOLUME_EXCEEDS_LIMIT", tooBig.ErrorCode);

        var ok = await commands.CreateCommandAsync(
            "user-1",
            slot.Account.Id,
            new PlaceOrderRequest("live-3", "MARKET_BUY", "EURUSD", 0.1m, null, null, null, null, null, ConfirmLive: true),
            CancellationToken.None);
        Assert.True(ok.Ok);
    }

    [Fact]
    public async Task Switching_active_account_scopes_queries_cleanly()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var accounts = new Mt5AccountService(db, clock, new InMemoryAuditLog(clock));
        var query = new BrokerAccountQuery(db, clock);

        var a1 = await accounts.CreatePairingSlotAsync("user-1", "Acc 1", "http://localhost:5280", CancellationToken.None);
        var a2 = await accounts.CreatePairingSlotAsync("user-1", "Acc 2", "http://localhost:5280", CancellationToken.None);

        Assert.Equal(a1.Account.Id, (await query.GetActiveForUserAsync("user-1", CancellationToken.None))!.AccountId);

        await accounts.ActivateAsync("user-1", a2.Account.Id, CancellationToken.None);
        var active = await query.GetActiveForUserAsync("user-1", CancellationToken.None);
        Assert.Equal(a2.Account.Id, active!.AccountId);
    }

    [Fact]
    public async Task Sync_upserts_and_prunes_pending_orders_quotes_and_real_bars()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var accounts = new Mt5AccountService(db, clock, new InMemoryAuditLog(clock));
        var sync = new Mt5SyncService(db, clock);

        var slot = await accounts.CreatePairingSlotAsync("user-1", "Orders+Quotes", "http://localhost:5280", CancellationToken.None);
        var entity = await db.Mt5Accounts.FindAsync(slot.Account.Id);

        var ord1 = new SyncPendingOrderDto(9001, "EURUSD", "BUY_LIMIT", 0.2m, 1.0750m, 1.0700m, 1.0850m, 1.0800m, "lim", BaseNow.AddMinutes(-10));
        var q1 = new SyncQuoteDto("EURUSD", 1.08012m, 1.08024m, 12, 5);
        var b1 = new SyncBarDto("EURUSD", "H1", BaseNow.AddHours(-1), 1.0790m, 1.0810m, 1.0785m, 1.0802m, 1200);
        var badBar = new SyncBarDto("EURUSD", "H1", BaseNow, 1.08m, 1.07m, 1.09m, 1.08m, 50); // high < low -> filtered

        var first = await sync.SyncAsync(
            entity!,
            new Mt5SyncPayload(1234, "Srv", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, [], [], [ord1], [q1], [b1, badBar]),
            CancellationToken.None);
        Assert.Equal(1, first.PendingOrdersSynced);
        Assert.Equal(1, first.QuotesSynced);
        Assert.Equal(1, first.BarsSynced);
        Assert.Single(await db.Mt5PendingOrders.ToListAsync());
        Assert.Single(await db.Mt5SymbolQuotes.ToListAsync());
        Assert.Single(await db.Mt5MarketBars.ToListAsync());

        // Legacy payload with PendingOrders = null must NOT prune existing pending orders.
        await sync.SyncAsync(
            entity!,
            new Mt5SyncPayload(1234, "Srv", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, [], [], null, null, null),
            CancellationToken.None);
        Assert.Single(await db.Mt5PendingOrders.ToListAsync());

        // Explicit empty list [] prunes removed pending orders atomically.
        await sync.SyncAsync(
            entity!,
            new Mt5SyncPayload(1234, "Srv", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, [], [], [], null, null),
            CancellationToken.None);
        Assert.Empty(await db.Mt5PendingOrders.ToListAsync());
    }

    [Fact]
    public void Tilt_risk_evaluator_flags_consecutive_losses_cooldown_and_lot_escalation()
    {
        var nowUtc = BaseNow.UtcDateTime;
        var trades = new List<ClosedTradeSummary>
        {
            new("t1", 1, "XAUUSD", "LONG", nowUtc.AddHours(-3), nowUtc.AddHours(-2), 0.1m, 2600m, 2610m, 100m, null, 1.0, true, null),
            new("t2", 2, "XAUUSD", "LONG", nowUtc.AddMinutes(-40), nowUtc.AddMinutes(-30), 0.1m, 2600m, 2595m, -50m, null, -0.5, true, null),
            new("t3", 3, "XAUUSD", "LONG", nowUtc.AddMinutes(-15), nowUtc.AddMinutes(-5), 0.1m, 2600m, 2590m, -100m, null, -1.0, true, null),
        };

        var high = TiltRiskEvaluator.Evaluate(trades, nowUtc, proposedVolume: 0.25m);
        Assert.Equal("high", high.Level);
        Assert.Equal(2, high.ConsecutiveLosses);
        Assert.True(high.IsLotEscalated);
        Assert.True(high.Reasons.Count >= 2);

        // Long cooldown after losses drops to caution (still 2 consecutive losses), normal lot.
        var caution = TiltRiskEvaluator.Evaluate(trades, nowUtc.AddHours(4), proposedVolume: 0.1m);
        Assert.Equal("caution", caution.Level);
        Assert.False(caution.IsLotEscalated);
    }

    [Fact]
    public async Task Cancel_order_requires_ticket_and_queues_cleanly()
    {
        await using var db = CreateDb();
        var clock = new MutableTimeProvider(BaseNow);
        var audit = new InMemoryAuditLog(clock);
        var accounts = new Mt5AccountService(db, clock, audit);
        var sync = new Mt5SyncService(db, clock);
        var commands = new TradeCommandService(db, clock, audit);

        var slot = await accounts.CreatePairingSlotAsync("user-1", "Cancel Test", "http://localhost:5280", CancellationToken.None);
        var entity = await db.Mt5Accounts.FindAsync(slot.Account.Id);
        await sync.SyncAsync(entity!, new Mt5SyncPayload(555, "Srv", "Demo", "USD", 100, 10000m, 10000m, 0m, 10000m, 0m, true, true, [], []), CancellationToken.None);

        var missingTicket = await commands.CreateCommandAsync(
            "user-1",
            slot.Account.Id,
            new PlaceOrderRequest("cxl-bad", "CANCEL_ORDER", "EURUSD", null, null, null, null, null, null),
            CancellationToken.None);
        Assert.False(missingTicket.Ok);
        Assert.Equal("INVALID_TICKET", missingTicket.ErrorCode);

        var valid = await commands.CreateCommandAsync(
            "user-1",
            slot.Account.Id,
            new PlaceOrderRequest("cxl-ok", "CANCEL_ORDER", "EURUSD", null, null, null, null, 9001, null),
            CancellationToken.None);
        Assert.True(valid.Ok);
        var claimed = await commands.ClaimPendingForAccountAsync(slot.Account.Id, CancellationToken.None);
        Assert.Single(claimed);
        Assert.Equal("CANCEL_ORDER", claimed[0].Action);
        Assert.Equal(9001, claimed[0].TargetTicket);

        var dto = TradeCommandDto.FromEntity(valid.Command!);
        Assert.Equal("CANCEL_ORDER", dto.Action);
        Assert.Equal("Sent", dto.Status);
    }
}
