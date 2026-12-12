using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class ReferenceDataController(
    IReferenceDataCacheService cacheService,
    RewardMaxDbContext dbContext) : ControllerBase
{
    /// <summary>
    /// Served in O(1) from startup In-Memory/Redis cache.
    /// </summary>
    [HttpGet("banks")]
    public ActionResult<IReadOnlyList<BankDto>> GetBanks()
        => Ok(cacheService.GetBanks());

    /// <summary>
    /// Served in O(1) from startup In-Memory/Redis cache.
    /// </summary>
    [HttpGet("platforms")]
    public ActionResult<IReadOnlyList<PlatformDto>> GetPlatforms()
        => Ok(cacheService.GetPlatforms());

    /// <summary>
    /// Served in O(1) from startup In-Memory/Redis cache (supports optional client query filtering).
    /// </summary>
    [HttpGet("categories")]
    public ActionResult<IReadOnlyList<CategoryDto>> GetCategories([FromQuery] string? q = null)
    {
        var categories = cacheService.GetCategories();
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(categories);
        }

        var term = q.Trim();
        var filtered = categories
            .Where(c => c.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Ok(filtered);
    }

    [HttpGet("platform-categories")]
    public async Task<ActionResult> GetPlatformCategories(CancellationToken cancellationToken)
    {
        var mappings = await dbContext.PlatformCategories
            .AsNoTracking()
            .Select(pc => new { pc.PlatformId, pc.CategoryId })
            .ToListAsync(cancellationToken);

        return Ok(mappings);
    }
}
