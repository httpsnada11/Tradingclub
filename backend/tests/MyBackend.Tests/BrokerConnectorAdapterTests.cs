using MyBackend.Modules.Brokers.Domain;
using MyBackend.Modules.Brokers.Infrastructure;
using Xunit;

namespace MyBackend.Tests;

public sealed class BrokerConnectorAdapterTests
{
    private static readonly BrokerAccountRef SampleAccount = new("mt5", "TradeQuo-Server", "123456");

    [Fact]
    public async Task MockConnector_VerifiesConnection_AndReturnsEmptyTrades()
    {
        var clock = new AdvanceableTimeProvider(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
        var mock = new MockBrokerConnector(clock);

        var verify = await mock.VerifyConnectionAsync(SampleAccount, CancellationToken.None);
        Assert.True(verify.Connected);
        Assert.Equal(clock.GetUtcNow().UtcDateTime, verify.CheckedAtUtc);

        var trades = await mock.FetchTradesAsync(SampleAccount, null, CancellationToken.None);
        Assert.Empty(trades);
    }

    [Fact]
    public async Task ResilientConnector_RetriesTransientFailures_ThenSucceeds()
    {
        var clock = new AdvanceableTimeProvider(DateTimeOffset.UtcNow);
        var attempts = 0;
        var inner = new StubConnector(
            verify: _ =>
            {
                attempts++;
                if (attempts < 3)
                {
                    throw new BrokerConnectorException("Transient network error.", isTransient: true);
                }
                return Task.FromResult(new BrokerVerificationResult(true, "ok", clock.GetUtcNow().UtcDateTime));
            });

        var resilient = new ResilientBrokerConnector(
            inner,
            new BrokerConnectorOptions { MaxRetries = 2, RetryBaseDelay = TimeSpan.Zero, CircuitFailureThreshold = 3 },
            clock);

        var res = await resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None);
        Assert.True(res.Connected);
        Assert.Equal(3, attempts);
        Assert.False(resilient.IsCircuitOpen);
    }

    [Fact]
    public async Task ResilientConnector_EnforcesTimeout()
    {
        var clock = new AdvanceableTimeProvider(DateTimeOffset.UtcNow);
        var inner = new StubConnector(verify: async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return new BrokerVerificationResult(true, "late", clock.GetUtcNow().UtcDateTime);
        });

        var resilient = new ResilientBrokerConnector(
            inner,
            new BrokerConnectorOptions { Timeout = TimeSpan.FromMilliseconds(50), MaxRetries = 0, RetryBaseDelay = TimeSpan.Zero },
            clock);

        var ex = await Assert.ThrowsAsync<BrokerConnectorException>(
            () => resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None));
        Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ResilientConnector_OpensCircuitAfterThreshold_AndRecoversAfterBreak()
    {
        var clock = new AdvanceableTimeProvider(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
        var shouldFail = true;
        var calls = 0;
        var inner = new StubConnector(verify: _ =>
        {
            calls++;
            if (shouldFail)
            {
                throw new BrokerConnectorException("down", isTransient: true);
            }
            return Task.FromResult(new BrokerVerificationResult(true, "recovered", clock.GetUtcNow().UtcDateTime));
        });

        var resilient = new ResilientBrokerConnector(
            inner,
            new BrokerConnectorOptions
            {
                MaxRetries = 0,
                RetryBaseDelay = TimeSpan.Zero,
                CircuitFailureThreshold = 2,
                CircuitBreakDuration = TimeSpan.FromSeconds(30)
            },
            clock);

        await Assert.ThrowsAsync<BrokerConnectorException>(() => resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None));
        Assert.False(resilient.IsCircuitOpen);

        await Assert.ThrowsAsync<BrokerConnectorException>(() => resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None));
        Assert.True(resilient.IsCircuitOpen);
        Assert.Equal(2, calls);

        // Fails fast while open (inner not called)
        var openEx = await Assert.ThrowsAsync<BrokerConnectorException>(() => resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None));
        Assert.Contains("circuit breaker is open", openEx.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, calls);

        // Advance past break duration -> recovers
        shouldFail = false;
        clock.Advance(TimeSpan.FromSeconds(31));
        var res = await resilient.VerifyConnectionAsync(SampleAccount, CancellationToken.None);
        Assert.True(res.Connected);
        Assert.False(resilient.IsCircuitOpen);
        Assert.Equal(3, calls);
    }

    private sealed class StubConnector(
        Func<CancellationToken, Task<BrokerVerificationResult>> verify) : IBrokerConnector
    {
        public Task<BrokerVerificationResult> VerifyConnectionAsync(BrokerAccountRef account, CancellationToken cancellationToken) =>
            verify(cancellationToken);

        public Task<IReadOnlyList<BrokerTradeSnapshot>> FetchTradesAsync(BrokerAccountRef account, DateTime? sinceUtc, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BrokerTradeSnapshot>>([]);
    }

    private sealed class AdvanceableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }
}
