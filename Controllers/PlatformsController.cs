using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/platforms")]
public sealed class PlatformsController(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService cacheService,
    IFuzzyMatchService fuzzyMatchService,
    IGeminiService geminiService) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("CatalogMutationPolicy")]
    public async Task<ActionResult<PlatformCreatedDto>> CreatePlatform(
        [FromBody] CreatePlatformRequest request,
        CancellationToken cancellationToken)
    {
        var duplicateCheck = await fuzzyMatchService.CheckDuplicatePlatformAsync(
            request.PlatformName,
            cancellationToken);

        if (duplicateCheck.IsDuplicate)
        {
            return Conflict(new
            {
                error = "A matching platform already exists.",
                stage = duplicateCheck.DetectionStage,
                matchedPlatformId = duplicateCheck.MatchedId,
                matchedPlatformName = duplicateCheck.MatchedName
            });
        }

        var normalizedName = string.Join(' ', request.PlatformName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var logoUrl = string.IsNullOrWhiteSpace(request.PlatformImageUrl)
            ? await geminiService.ResolveLogoUrlAsync("merchant or shopping platform", normalizedName, request.Description, cancellationToken)
            : request.PlatformImageUrl.Trim();

        var entity = new Platform
        {
            PlatformName = normalizedName,
            PlatformImageUrl = logoUrl
        };

        dbContext.Platforms.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var existingCategories = cacheService.GetCategories();
        var matchedCategoryIds = await geminiService.ResolvePlatformCategoryIdsAsync(
            normalizedName,
            existingCategories,
            request.Description,
            cancellationToken);

        if (matchedCategoryIds.Count > 0)
        {
            var links = matchedCategoryIds.Select(categoryId => new PlatformCategory
            {
                PlatformId = entity.PlatformId,
                CategoryId = categoryId
            });
            dbContext.PlatformCategories.AddRange(links);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await cacheService.RefreshPlatformsAsync(cancellationToken);

        var matchedNames = existingCategories
            .Where(c => matchedCategoryIds.Contains(c.CategoryId))
            .Select(c => c.CategoryName)
            .ToList();

        var dto = new PlatformCreatedDto(
            entity.PlatformId,
            entity.PlatformName,
            entity.PlatformImageUrl,
            matchedCategoryIds,
            matchedNames);

        return Created("/api/platforms", dto);
    }
}
