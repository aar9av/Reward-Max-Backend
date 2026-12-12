using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RewardMax.Api.DTOs;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/recommendations")]
public sealed class RecommendationsController(
    IRecommendationService recommendationService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<RecommendationsResponseDto>> GetRecommendations(
        [FromQuery(Name = "category_id")] long categoryId,
        CancellationToken cancellationToken)
    {
        if (categoryId <= 0)
        {
            return BadRequest(new { error = "A valid positive category_id query parameter is required." });
        }

        try
        {
            var response = await recommendationService.GetRecommendationsAsync(
                currentUser.UserId,
                categoryId,
                cancellationToken);

            if (response is null)
            {
                return NotFound(new { error = $"Category with ID {categoryId} was not found." });
            }

            return Ok(response);
        }
        catch (AiServiceUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }
}
