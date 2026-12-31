using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Data;
using MyBackend.Modules.SocialTrading.Infrastructure;

namespace MyBackend.Modules.SocialTrading.Application;

public sealed record SocialTradingAuthOutcome(int StatusCode, string? Url, string? ErrorCode)
{
    public static SocialTradingAuthOutcome Ok(string url) => new(StatusCodes.Status200OK, url, null);
    public static SocialTradingAuthOutcome Fail(int statusCode, string errorCode) => new(statusCode, null, errorCode);
}

public sealed class SocialTradingAuthService
{
    private readonly AppDbContext _db;
    private readonly IB2CopyAuthClient _client;
    private readonly IMt5OwnershipVerifier _ownershipVerifier;
    private readonly IOptionsMonitor<SocialTradingB2CopyOptions> _options;
    private readonly ILogger<SocialTradingAuthService> _logger;

    public SocialTradingAuthService(
        AppDbContext db,
        IB2CopyAuthClient client,
        IMt5OwnershipVerifier ownershipVerifier,
        IOptionsMonitor<SocialTradingB2CopyOptions> options,
        ILogger<SocialTradingAuthService> logger)
    {
        _db = db;
        _client = client;
        _ownershipVerifier = ownershipVerifier;
        _options = options;
        _logger = logger;
    }

    public async Task<SocialTradingAuthOutcome> GetAuthUrlAsync(
        string userId,
        Guid? requestedAccountId,
        CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        if (!opt.IsConfigured())
        {
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status503ServiceUnavailable, "SSO_NOT_CONFIGURED");
        }

        var allowedServers = new HashSet<string>(
            (opt.AllowedBrokerServers ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var rows = await _db.Mt5Accounts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.RevokedAtUtc == null && a.AccountLogin != null && a.BrokerServer != null)
            .Select(a => new AccountRow(a.Id, a.AccountLogin!.Value, a.BrokerServer!, a.IsActive, a.LastHeartbeatAtUtc, a.CreatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Only accounts on allowed servers and with a real login are eligible.
        var eligible = rows
            .Where(a => a.AccountLogin > 0 && allowedServers.Contains(a.BrokerServer.Trim()))
            .ToList();

        AccountRow? selected;
        if (requestedAccountId.HasValue)
        {
            var owned = rows.FirstOrDefault(a => a.Id == requestedAccountId.Value);
            if (owned is null)
            {
                // Do not reveal cross-user existence.
                return SocialTradingAuthOutcome.Fail(StatusCodes.Status404NotFound, "ACCOUNT_NOT_FOUND");
            }
            if (!eligible.Any(a => a.Id == owned.Id))
            {
                return SocialTradingAuthOutcome.Fail(StatusCodes.Status404NotFound, "ACCOUNT_NOT_FOUND");
            }
            selected = owned;
        }
        else
        {
            selected = eligible
                .OrderByDescending(a => a.IsActive)
                .ThenByDescending(a => a.LastHeartbeatAtUtc ?? DateTime.MinValue)
                .ThenByDescending(a => a.CreatedAtUtc)
                .FirstOrDefault();
        }

        if (selected is null)
        {
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status404NotFound, "NO_LINKED_MT_ACCOUNT");
        }

        // Refuse when same (login, server) is linked to more than one active (non-revoked) user.
        var normalizedServer = selected.BrokerServer.Trim();
        var candidateUsers = await _db.Mt5Accounts
            .AsNoTracking()
            .Where(a => a.RevokedAtUtc == null && a.AccountLogin == selected.AccountLogin && a.BrokerServer != null)
            .Select(a => new { a.UserId, a.BrokerServer })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var shareCount = candidateUsers
            .Where(a => string.Equals(a.BrokerServer!.Trim(), normalizedServer, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.UserId)
            .Distinct()
            .Count();

        if (shareCount > 1)
        {
            _logger.LogWarning(
                "SocialTrading SSO refused: shared MT login across active users. Mt5AccountId={Mt5AccountId}",
                selected.Id);
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status404NotFound, "NO_LINKED_MT_ACCOUNT");
        }

        var ownership = await _ownershipVerifier.VerifyAsync(
            new SocialTradingOwnershipContext(userId, selected.Id, selected.AccountLogin, selected.BrokerServer),
            cancellationToken).ConfigureAwait(false);

        if (ownership.Status != SocialTradingOwnershipStatus.Allowed)
        {
            _logger.LogInformation(
                "SocialTrading SSO refused by ownership verifier. Mt5AccountId={Mt5AccountId} Status={Status} Detail={Detail}",
                selected.Id,
                ownership.Status,
                ownership.DetailCode);
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status404NotFound, "NO_LINKED_MT_ACCOUNT");
        }

        var request = new B2CopyAuthRequest
        {
            AccountId = selected.AccountLogin.ToString(System.Globalization.CultureInfo.InvariantCulture),
            SecretKey = opt.SecretKey,
            InvestmentPlatformId = opt.InvestmentPlatformId.Trim()
        };

        var result = await _client.GetAuthUrlAsync(request, cancellationToken).ConfigureAwait(false);
        return MapResult(result, opt);
    }

    private static SocialTradingAuthOutcome MapResult(B2CopyAuthResult result, SocialTradingB2CopyOptions opt)
    {
        if (result.Kind == B2CopyAuthResultKind.Timeout)
        {
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status504GatewayTimeout, "B2COPY_TIMEOUT");
        }

        if (result.Kind != B2CopyAuthResultKind.Success || string.IsNullOrWhiteSpace(result.Url))
        {
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status502BadGateway, "B2COPY_UPSTREAM_ERROR");
        }

        if (!IsSafeReturnedUrl(result.Url, opt.AllowedHost))
        {
            return SocialTradingAuthOutcome.Fail(StatusCodes.Status502BadGateway, "B2COPY_UPSTREAM_ERROR");
        }

        return SocialTradingAuthOutcome.Ok(result.Url);
    }

    internal static bool IsSafeReturnedUrl(string? url, string allowedHost)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (!uri.IsDefaultPort) return false; // require 443
        var expectedHost = SocialTradingB2CopyOptions.NormalizeHost(allowedHost);
        var actualHost = SocialTradingB2CopyOptions.NormalizeHost(uri.Host);
        if (!string.Equals(actualHost, expectedHost, StringComparison.OrdinalIgnoreCase)) return false;
        // token must be present in path (non-root)
        var path = uri.AbsolutePath;
        if (string.IsNullOrEmpty(path) || path == "/") return false;
        // require at least one non-slash path segment
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0) return false;
        return true;
    }

    private sealed record AccountRow(
        Guid Id,
        long AccountLogin,
        string BrokerServer,
        bool IsActive,
        DateTime? LastHeartbeatAtUtc,
        DateTime CreatedAtUtc);
}
