using MyBackend.Modules.Brokers.Domain;

namespace MyBackend.Modules.Brokers.Infrastructure;

/// <summary>
/// Resilience decorator providing per-attempt timeouts, retries with exponential backoff,
/// and a circuit breaker around any <see cref="IBrokerConnector"/> implementation.
/// </summary>
public sealed class ResilientBrokerConnector(
    IBrokerConnector inner,
    BrokerConnectorOptions options,
    TimeProvider clock) : IBrokerConnector
{
    private readonly object _gate = new();
    private int _consecutiveFailures;
    private DateTimeOffset? _openedUntilUtc;

    public bool IsCircuitOpen
    {
        get
        {
            lock (_gate)
            {
                return _openedUntilUtc.HasValue && clock.GetUtcNow() < _openedUntilUtc.Value;
            }
        }
    }

    public Task<BrokerVerificationResult> VerifyConnectionAsync(
        BrokerAccountRef account,
        CancellationToken cancellationToken) =>
        ExecuteAsync(ct => inner.VerifyConnectionAsync(account, ct), cancellationToken);

    public Task<IReadOnlyList<BrokerTradeSnapshot>> FetchTradesAsync(
        BrokerAccountRef account,
        DateTime? sinceUtc,
        CancellationToken cancellationToken) =>
        ExecuteAsync(ct => inner.FetchTradesAsync(account, sinceUtc, ct), cancellationToken);

    private async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        EnsureCircuitClosed();

        Exception? lastException = null;
        var maxAttempts = Math.Max(1, options.MaxRetries + 1);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(options.Timeout);
                var result = await action(timeoutCts.Token);
                RecordSuccess();
                return result;
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                lastException = new BrokerConnectorException("Broker connector request timed out.", isTransient: true, ex);
            }
            catch (BrokerConnectorException ex) when (ex.IsTransient)
            {
                lastException = ex;
            }

            if (attempt < maxAttempts)
            {
                var delay = TimeSpan.FromMilliseconds(options.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1));
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, cancellationToken);
                }
            }
        }

        RecordFailure();
        throw lastException ?? new BrokerConnectorException("Broker connector request failed.");
    }

    private void EnsureCircuitClosed()
    {
        lock (_gate)
        {
            if (_openedUntilUtc.HasValue && clock.GetUtcNow() < _openedUntilUtc.Value)
            {
                throw new BrokerConnectorException("Broker connector circuit breaker is open.", isTransient: true);
            }
        }
    }

    private void RecordSuccess()
    {
        lock (_gate)
        {
            _consecutiveFailures = 0;
            _openedUntilUtc = null;
        }
    }

    private void RecordFailure()
    {
        lock (_gate)
        {
            _consecutiveFailures++;
            if (_consecutiveFailures >= Math.Max(1, options.CircuitFailureThreshold))
            {
                _openedUntilUtc = clock.GetUtcNow().Add(options.CircuitBreakDuration);
            }
        }
    }
}
