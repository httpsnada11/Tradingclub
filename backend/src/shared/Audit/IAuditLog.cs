namespace MyBackend.Shared.Audit;

/// <summary>
/// Shared admin audit port. Admin endpoints call this whenever they change data
/// so an audit trail can be added without coupling modules to a storage choice.
/// </summary>
public interface IAuditLog
{
    AuditEntry Record(
        string actorUserId,
        string action,
        string target,
        IReadOnlyDictionary<string, string?>? metadata = null);
}

public sealed record AuditEntry(
    string Id,
    DateTimeOffset OccurredAt,
    string ActorUserId,
    string Action,
    string Target,
    IReadOnlyDictionary<string, string?> Metadata);
