namespace MyBackend.Modules.SocialTrading.Application;

public interface IB2CopyAuthClient
{
    Task<B2CopyAuthResult> GetAuthUrlAsync(B2CopyAuthRequest request, CancellationToken cancellationToken);
}
