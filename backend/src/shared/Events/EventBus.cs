using System.Collections.Concurrent;

namespace MyBackend.Shared.Events;

public interface IIntegrationEvent
{
    string Name { get; }
    DateTimeOffset OccurredAt { get; }
}

public abstract record IntegrationEvent(string Name) : IIntegrationEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// In-process event bus for cross-module communication. The interface is
/// deliberately broker-shaped (publish/subscribe) so it can later be backed by
/// RabbitMQ, Azure Service Bus, or similar without changing publishers.
/// </summary>
public interface IEventBus
{
    ValueTask PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;

    IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, ValueTask> handler)
        where TEvent : IIntegrationEvent;
}

public sealed class InProcessEventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Func<IIntegrationEvent, CancellationToken, ValueTask>>> _handlers = new();
    private readonly object _gate = new();

    public async ValueTask PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        if (!_handlers.TryGetValue(typeof(TEvent), out var handlers))
        {
            return;
        }

        Func<IIntegrationEvent, CancellationToken, ValueTask>[] snapshot;
        lock (_gate)
        {
            snapshot = handlers.ToArray();
        }

        foreach (var handler in snapshot)
        {
            await handler(@event, cancellationToken);
        }
    }

    public IDisposable Subscribe<TEvent>(Func<TEvent, CancellationToken, ValueTask> handler)
        where TEvent : IIntegrationEvent
    {
        var handlers = _handlers.GetOrAdd(typeof(TEvent), _ => new List<Func<IIntegrationEvent, CancellationToken, ValueTask>>());
        var wrapper = new Func<IIntegrationEvent, CancellationToken, ValueTask>((@event, token) => handler((TEvent)@event, token));

        lock (_gate)
        {
            handlers.Add(wrapper);
        }

        return new Subscription(() =>
        {
            lock (_gate)
            {
                handlers.Remove(wrapper);
            }
        });
    }

    private sealed class Subscription(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;

        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
