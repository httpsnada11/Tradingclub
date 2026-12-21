using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MyBackend.Modules.News.Application;

namespace MyBackend.Modules.News.Infrastructure;

internal sealed class NewsSyncHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<NewsOptions> _options;
    private readonly ILogger<NewsSyncHostedService> _logger;

    public NewsSyncHostedService(IServiceScopeFactory scopeFactory, IOptions<NewsOptions> options, ILogger<NewsSyncHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run once shortly after startup so feed is not empty on first load.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await RunOnce(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromSeconds(Math.Max(30, _options.Value.SyncIntervalSeconds));
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            await RunOnce(stoppingToken);
        }
    }

    private async Task RunOnce(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var sync = scope.ServiceProvider.GetRequiredService<INewsSyncService>();
            var added = await sync.SyncAsync(cancellationToken);
            _logger.LogInformation("News sync run finished. Added={Added}", added);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "News sync run failed.");
        }
    }
}
