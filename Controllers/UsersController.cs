using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(
    RewardMaxDbContext dbContext,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == currentUser.UserId, cancellationToken);

        if (user is null)
        {
            return NotFound();
        }

        return Ok(new UserProfileDto(user.UserId, user.Uid, user.ProfilePictureUrl, user.CreatedAt));
    }

    [HttpPost("sync")]
    public async Task<ActionResult<UserProfileDto>> SyncProfile(
        [FromBody] SyncUserRequest request,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.UserId == currentUser.UserId, cancellationToken);

        if (user is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrWhiteSpace(request.ProfilePictureUrl))
        {
            user.ProfilePictureUrl = request.ProfilePictureUrl.Trim();
            user.UpdatedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Ok(new UserProfileDto(user.UserId, user.Uid, user.ProfilePictureUrl, user.CreatedAt));
    }
}
