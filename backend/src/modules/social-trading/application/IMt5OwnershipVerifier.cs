namespace MyBackend.Modules.SocialTrading.Application;

public enum SocialTradingOwnershipStatus
{
    Allowed,
    NotVerified,
    FailedClosed
}

public sealed record SocialTradingOwnershipResult(SocialTradingOwnershipStatus Status, string? DetailCode = null)
{
    public static readonly SocialTradingOwnershipResult Allowed = new(SocialTradingOwnershipStatus.Allowed);
    public static SocialTradingOwnershipResult NotVerified(string detail) => new(SocialTradingOwnershipStatus.NotVerified, detail);
    public static SocialTradingOwnershipResult FailedClosed(string detail) => new(SocialTradingOwnershipStatus.FailedClosed, detail);
}

public sealed record SocialTradingOwnershipContext(
    string UserId,
    Guid Mt5AccountId,
    long AccountLogin,
    string BrokerServer);

public interface IMt5OwnershipVerifier
{
    Task<SocialTradingOwnershipResult> VerifyAsync(
        SocialTradingOwnershipContext context,
        CancellationToken cancellationToken);
}
