using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/user/preferences/platforms")]
public sealed class PreferencesController(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService cacheService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PlatformPreferenceDto>>> GetPlatformPreferences(
        CancellationToken cancellationToken)
    {
        var allPlatforms = cacheService.GetPlatforms();
        var userPrefs = await dbContext.UserPlatformPreferences
            .AsNoTracking()
            .Where(p => p.UserId == currentUser.UserId)
            .ToDictionaryAsync(p => p.PlatformId, p => p.IsPreferred, cancellationToken);

        var result = allPlatforms
            .Select(p => new PlatformPreferenceDto(
                p.PlatformId,
                p.PlatformName,
                p.PlatformImageUrl,
                userPrefs.GetValueOrDefault(p.PlatformId, false)))
            .ToList();

        return Ok(result);
    }

    [HttpPut]
    public async Task<ActionResult<IReadOnlyList<PlatformPreferenceDto>>> UpdatePlatformPreferences(
        [FromBody] UpdatePlatformPreferencesRequest request,
        CancellationToken cancellationToken)
    {
        var validPlatformIds = cacheService.GetPlatforms().Select(p => p.PlatformId).ToHashSet();
        var invalidIds = request.Preferences
            .Where(p => !validPlatformIds.Contains(p.PlatformId))
            .Select(p => p.PlatformId)
            .ToList();

        if (invalidIds.Count > 0)
        {
            return BadRequest(new { error = "Invalid platform IDs supplied.", invalidIds });
        }

        var existingPrefs = await dbContext.UserPlatformPreferences
            .Where(p => p.UserId == currentUser.UserId)
            .ToDictionaryAsync(p => p.PlatformId, cancellationToken);

        foreach (var item in request.Preferences)
        {
            if (existingPrefs.TryGetValue(item.PlatformId, out var existing))
            {
                existing.IsPreferred = item.IsPreferred;
            }
            else
            {
                dbContext.UserPlatformPreferences.Add(new UserPlatformPreference
                {
                    UserId = currentUser.UserId,
                    PlatformId = item.PlatformId,
                    IsPreferred = item.IsPreferred
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetPlatformPreferences(cancellationToken);
    }
}
