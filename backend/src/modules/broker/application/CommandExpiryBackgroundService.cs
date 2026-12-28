namespace MyBackend.Modules.Broker.Application;

/// <summary>
/// Periodically marks overdue Pending/Sent MT5 trade commands as Expired so
/// stale orders can never execute late after a terminal reconnect.
/// </summary>
public sealed class CommandExpiryBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CommandExpiryBackgroundService> _logger;

    public CommandExpiryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<CommandExpiryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var commands = scope.ServiceProvider.GetRequiredService<TradeCommandService>();
                var expired = await commands.ExpireOverdueAsync(stoppingToken);
                if (expired > 0)
                {
                    _logger.LogInformation("Expired {Count} overdue MT5 trade command(s).", expired);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MT5 command expiry sweep failed.");
            }
        }
    }
}
