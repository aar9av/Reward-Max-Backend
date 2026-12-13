using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RewardMax.Api.Data;
using RewardMax.Api.Options;

namespace RewardMax.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/jobs")]
public sealed class JobsController(
    RewardMaxDbContext dbContext,
    IOptions<CleanupJobOptions> cleanupOptions,
    ILogger<JobsController> logger) : ControllerBase
{
    /// <summary>
    /// Purges expired offers from the Offers TTL cache when triggered by an external
    /// scheduler (e.g., GitHub Actions nightly cron on Render Free Tier).
    /// Protected by the X-Cron-Secret header matching CleanupJob:CronSecret.
    /// </summary>
    [HttpPost("cleanup-offers")]
    public async Task<IActionResult> CleanupExpiredOffers(CancellationToken cancellationToken)
    {
        var expectedSecret = cleanupOptions.Value.CronSecret;
        if (string.IsNullOrWhiteSpace(expectedSecret))
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { error = "CleanupJob:CronSecret is not configured." });
        }

        var providedSecret = Request.Headers["X-Cron-Secret"].FirstOrDefault();
        if (string.IsNullOrEmpty(providedSecret) || !SecretsMatch(expectedSecret, providedSecret))
        {
            return Unauthorized(new { error = "Invalid or missing X-Cron-Secret header." });
        }

        var deletedCount = await dbContext.Database.ExecuteSqlRawAsync(
            "DELETE FROM Offers WHERE expiry_date < CURRENT_TIMESTAMP;",
            cancellationToken);

        logger.LogInformation("Scheduled HTTP cleanup deleted {DeletedCount} expired offers.", deletedCount);
        return Ok(new { deletedOffers = deletedCount, executedAtUtc = DateTime.UtcNow });
    }

    private static bool SecretsMatch(string expected, string provided)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
