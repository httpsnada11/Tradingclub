using System.Collections.Concurrent;

namespace MyBackend.Shared.Audit;

/// <summary>
/// Scaffold implementation. Swap for a durable audit store without changing the
/// <see cref="IAuditLog"/> port used by admin endpoints.
/// </summary>
public sealed class InMemoryAuditLog : IAuditLog
{
    private readonly ConcurrentQueue<AuditEntry> _entries = new();
    private readonly TimeProvider _timeProvider;

    public InMemoryAuditLog(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public AuditEntry Record(
        string actorUserId,
        string action,
        string target,
        IReadOnlyDictionary<string, string?>? metadata = null)
    {
        var entry = new AuditEntry(
            Guid.NewGuid().ToString("N"),
            _timeProvider.GetUtcNow(),
            actorUserId,
            action,
            target,
            metadata ?? new Dictionary<string, string?>());

        _entries.Enqueue(entry);
        return entry;
    }

    public IReadOnlyList<AuditEntry> Snapshot() => _entries.ToArray();
}
