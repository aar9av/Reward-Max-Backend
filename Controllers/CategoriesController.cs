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
[Route("api/categories")]
public sealed class CategoriesController(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService cacheService,
    IFuzzyMatchService fuzzyMatchService) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("CatalogMutationPolicy")]
    public async Task<ActionResult<CategoryDto>> CreateCategory(
        [FromBody] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var duplicateCheck = await fuzzyMatchService.CheckDuplicateCategoryAsync(
            request.CategoryName,
            cancellationToken);

        if (duplicateCheck.IsDuplicate)
        {
            return Conflict(new
            {
                error = "A matching category already exists.",
                stage = duplicateCheck.DetectionStage,
                matchedCategoryId = duplicateCheck.MatchedId,
                matchedCategoryName = duplicateCheck.MatchedName
            });
        }

        var normalizedName = string.Join(' ', request.CategoryName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var entity = new Category
        {
            CategoryName = normalizedName,
            CategoryImageUrl = string.IsNullOrWhiteSpace(request.CategoryImageUrl)
                ? null
                : request.CategoryImageUrl.Trim()
        };

        dbContext.Categories.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Keep O(1) startup cache synchronized
        await cacheService.RefreshCategoriesAsync(cancellationToken);

        var dto = new CategoryDto(entity.CategoryId, entity.CategoryName, entity.CategoryImageUrl);
        return Created($"/api/categories?q={Uri.EscapeDataString(dto.CategoryName)}", dto);
    }
}
