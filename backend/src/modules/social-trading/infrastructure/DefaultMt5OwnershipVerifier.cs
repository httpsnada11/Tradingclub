using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.SocialTrading.Application;

namespace MyBackend.Modules.SocialTrading.Infrastructure;

public sealed class DefaultMt5OwnershipVerifier : IMt5OwnershipVerifier
{
    private readonly IOptionsMonitor<SocialTradingB2CopyOptions> _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DefaultMt5OwnershipVerifier> _logger;

    public DefaultMt5OwnershipVerifier(
        IOptionsMonitor<SocialTradingB2CopyOptions> options,
        IHostEnvironment environment,
        ILogger<DefaultMt5OwnershipVerifier> logger)
    {
        _options = options;
        _environment = environment;
        _logger = logger;
    }

    public Task<SocialTradingOwnershipResult> VerifyAsync(
        SocialTradingOwnershipContext context,
        CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        if (opt.IsOwnershipCheckDisabled())
        {
            _logger.LogWarning(
                "SocialTrading SSO ownership check explicitly disabled by configuration. Environment={Environment} Mt5AccountId={Mt5AccountId}",
                _environment.EnvironmentName,
                context.Mt5AccountId);
            return Task.FromResult(SocialTradingOwnershipResult.Allowed);
        }

        if (_environment.IsDevelopment() || _environment.IsEnvironment("Testing"))
        {
            return Task.FromResult(SocialTradingOwnershipResult.Allowed);
        }

        // Production/Staging (and any non-dev/non-testing env): fail closed until a real verifier is configured.
        _logger.LogInformation(
            "SocialTrading SSO blocked: ownership verifier is not configured for this environment. Environment={Environment} Mt5AccountId={Mt5AccountId}",
            _environment.EnvironmentName,
            context.Mt5AccountId);
        return Task.FromResult(SocialTradingOwnershipResult.FailedClosed("OWNERSHIP_VERIFIER_NOT_CONFIGURED"));
    }
}
