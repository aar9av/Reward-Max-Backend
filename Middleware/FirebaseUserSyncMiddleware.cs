using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RewardMax.Api.Data;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Middleware;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public const string UserIdItemKey = "RewardMaxUserId";
    public const string FirebaseUidItemKey = "RewardMaxFirebaseUid";

    public long UserId
    {
        get
        {
            var context = httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("No active HttpContext.");
            if (context.Items.TryGetValue(UserIdItemKey, out var value) && value is long userId)
            {
                return userId;
            }
            throw new UnauthorizedAccessException("Authenticated user ID could not be resolved.");
        }
    }

    public string FirebaseUid
    {
        get
        {
            var context = httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("No active HttpContext.");
            if (context.Items.TryGetValue(FirebaseUidItemKey, out var value) && value is string uid)
            {
                return uid;
            }
            throw new UnauthorizedAccessException("Authenticated Firebase UID could not be resolved.");
        }
    }
}

/// <summary>
/// Resolves an authenticated Firebase UID from the verified JWT into a local Users row
/// using an atomic PostgreSQL upsert so concurrent first-login requests never collide on uid.
/// </summary>
public sealed class FirebaseUserSyncMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        RewardMaxDbContext dbContext,
        IMemoryCache memoryCache)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var firebaseUid = context.User.FindFirstValue("user_id")
                ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub");

            if (!string.IsNullOrWhiteSpace(firebaseUid))
            {
                var cacheKey = $"uid_map:{firebaseUid}";
                if (!memoryCache.TryGetValue(cacheKey, out long userId))
                {
                    var pictureUrl = context.User.FindFirstValue("picture");

                    await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO users (uid, profile_picture_url, created_at, updated_at)
                        VALUES ({firebaseUid}, {pictureUrl}, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                        ON CONFLICT (uid) DO NOTHING;
                        """, context.RequestAborted);

                    userId = await dbContext.Users
                        .AsNoTracking()
                        .Where(u => u.Uid == firebaseUid)
                        .Select(u => u.UserId)
                        .FirstAsync(context.RequestAborted);

                    memoryCache.Set(cacheKey, userId, TimeSpan.FromMinutes(30));
                }

                context.Items[CurrentUserService.UserIdItemKey] = userId;
                context.Items[CurrentUserService.FirebaseUidItemKey] = firebaseUid;
            }
        }

        await next(context);
    }
}
