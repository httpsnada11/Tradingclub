namespace MyBackend.Modules.Dashboard.Domain;

public enum BrokerVerificationStatus
{
    Verified,
    Pending,
    Unverified,
}

public sealed record BrokerStatus(
    BrokerVerificationStatus Status,
    string? BrokerName,
    string Message)
{
    public bool NeedsAttention =>
        Status is BrokerVerificationStatus.Pending or BrokerVerificationStatus.Unverified;
}

public sealed record UserGreeting(
    DateOnly Today,
    string FirstName,
    string FullName,
    BrokerStatus Broker);
