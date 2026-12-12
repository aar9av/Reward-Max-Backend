using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Workers;

/// <summary>
/// Warms the O(1) reference data cache (Banks, Platforms, Categories) on application startup.
/// </summary>
public sealed class CacheWarmupHostedService(
    IReferenceDataCacheService cacheService,
    ILogger<CacheWarmupHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await cacheService.WarmUpAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to warm reference data cache on startup.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
