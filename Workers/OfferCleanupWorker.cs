using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RewardMax.Api.Data;
using RewardMax.Api.Options;

namespace RewardMax.Api.Workers;

/// <summary>
/// Nightly cron worker that runs at 12:00 AM (configured UTC hour/minute) to purge expired offers:
/// DELETE FROM Offers WHERE expiry_date &lt; CURRENT_TIMESTAMP
/// </summary>
public sealed class OfferCleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CleanupJobOptions> options,
    ILogger<OfferCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("OfferCleanupWorker started. Scheduled daily at {Hour:D2}:{Minute:D2} UTC.",
            options.Value.RunAtUtcHour, options.Value.RunAtUtcMinute);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = ComputeDelayUntilNextRun(
                DateTime.UtcNow,
                options.Value.RunAtUtcHour,
                options.Value.RunAtUtcMinute);

            logger.LogDebug("Next expired offers cleanup scheduled in {Delay}.", delay);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            await PurgeExpiredOffersAsync(stoppingToken);
        }
    }

    internal async Task<int> PurgeExpiredOffersAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<RewardMaxDbContext>();

            var deletedCount = await dbContext.Database.ExecuteSqlRawAsync(
                "DELETE FROM Offers WHERE expiry_date < CURRENT_TIMESTAMP;",
                cancellationToken);

            logger.LogInformation("Nightly cleanup deleted {DeletedCount} expired offers.", deletedCount);
            return deletedCount;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error occurred while purging expired offers.");
            return 0;
        }
    }

    internal static TimeSpan ComputeDelayUntilNextRun(DateTime nowUtc, int hour, int minute)
    {
        var clampedHour = Math.Clamp(hour, 0, 23);
        var clampedMinute = Math.Clamp(minute, 0, 59);

        var nextRun = new DateTime(
            nowUtc.Year,
            nowUtc.Month,
            nowUtc.Day,
            clampedHour,
            clampedMinute,
            0,
            DateTimeKind.Utc);

        if (nextRun <= nowUtc)
        {
            nextRun = nextRun.AddDays(1);
        }

        return nextRun - nowUtc;
    }
}
