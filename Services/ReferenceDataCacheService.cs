using System.Collections.Frozen;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Options;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Services;

/// <summary>
/// Loads Banks, Platforms, and Categories on startup and serves O(1) snapshots
/// from IMemoryCache (with optional Redis distributed cache mirroring).
/// </summary>
public sealed class ReferenceDataCacheService(
    IServiceScopeFactory scopeFactory,
    IMemoryCache memoryCache,
    IOptions<CacheOptions> cacheOptions,
    ILogger<ReferenceDataCacheService> logger,
    IDistributedCache? distributedCache = null) : IReferenceDataCacheService
{
    private const string SnapshotCacheKey = "rewardmax:reference_data:snapshot";
    private const string RedisBanksKey = "rewardmax:banks";
    private const string RedisPlatformsKey = "rewardmax:platforms";
    private const string RedisCategoriesKey = "rewardmax:categories";

    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private sealed record ReferenceSnapshot(
        IReadOnlyList<BankDto> Banks,
        FrozenDictionary<long, BankDto> BanksById,
        IReadOnlyList<PlatformDto> Platforms,
        FrozenDictionary<long, PlatformDto> PlatformsById,
        IReadOnlyList<CategoryDto> Categories,
        FrozenDictionary<long, CategoryDto> CategoriesById);

    public async Task WarmUpAsync(CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RewardMaxDbContext>();

            var banks = await db.Banks
                .AsNoTracking()
                .OrderBy(b => b.BankName)
                .Select(b => new BankDto(b.BankId, b.BankName, b.BankLogoUrl))
                .ToListAsync(cancellationToken);

            var platforms = await db.Platforms
                .AsNoTracking()
                .OrderBy(p => p.PlatformName)
                .Select(p => new PlatformDto(p.PlatformId, p.PlatformName, p.PlatformImageUrl))
                .ToListAsync(cancellationToken);

            var categories = await db.Categories
                .AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .Select(c => new CategoryDto(c.CategoryId, c.CategoryName, c.CategoryImageUrl))
                .ToListAsync(cancellationToken);

            var snapshot = BuildSnapshot(banks, platforms, categories);
            memoryCache.Set(SnapshotCacheKey, snapshot);

            await MirrorToRedisIfEnabledAsync(banks, platforms, categories, cancellationToken);

            logger.LogInformation(
                "Reference data cache warmed: {BankCount} banks, {PlatformCount} platforms, {CategoryCount} categories.",
                banks.Count, platforms.Count, categories.Count);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task RefreshBanksAsync(CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RewardMaxDbContext>();

            var banks = await db.Banks
                .AsNoTracking()
                .OrderBy(b => b.BankName)
                .Select(b => new BankDto(b.BankId, b.BankName, b.BankLogoUrl))
                .ToListAsync(cancellationToken);

            var current = GetSnapshot();
            var updated = BuildSnapshot(banks, current.Platforms, current.Categories);
            memoryCache.Set(SnapshotCacheKey, updated);

            if (cacheOptions.Value.UseRedis && distributedCache is not null)
            {
                await distributedCache.SetStringAsync(
                    RedisBanksKey,
                    JsonSerializer.Serialize(banks),
                    cancellationToken);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task RefreshPlatformsAsync(CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RewardMaxDbContext>();

            var platforms = await db.Platforms
                .AsNoTracking()
                .OrderBy(p => p.PlatformName)
                .Select(p => new PlatformDto(p.PlatformId, p.PlatformName, p.PlatformImageUrl))
                .ToListAsync(cancellationToken);

            var current = GetSnapshot();
            var updated = BuildSnapshot(current.Banks, platforms, current.Categories);
            memoryCache.Set(SnapshotCacheKey, updated);

            if (cacheOptions.Value.UseRedis && distributedCache is not null)
            {
                await distributedCache.SetStringAsync(
                    RedisPlatformsKey,
                    JsonSerializer.Serialize(platforms),
                    cancellationToken);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task RefreshCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RewardMaxDbContext>();

            var categories = await db.Categories
                .AsNoTracking()
                .OrderBy(c => c.CategoryName)
                .Select(c => new CategoryDto(c.CategoryId, c.CategoryName, c.CategoryImageUrl))
                .ToListAsync(cancellationToken);

            var current = GetSnapshot();
            var updated = BuildSnapshot(current.Banks, current.Platforms, categories);
            memoryCache.Set(SnapshotCacheKey, updated);

            if (cacheOptions.Value.UseRedis && distributedCache is not null)
            {
                await distributedCache.SetStringAsync(
                    RedisCategoriesKey,
                    JsonSerializer.Serialize(categories),
                    cancellationToken);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public IReadOnlyList<BankDto> GetBanks() => GetSnapshot().Banks;

    public IReadOnlyList<PlatformDto> GetPlatforms() => GetSnapshot().Platforms;

    public IReadOnlyList<CategoryDto> GetCategories() => GetSnapshot().Categories;

    public BankDto? GetBankById(long bankId) =>
        GetSnapshot().BanksById.GetValueOrDefault(bankId);

    public PlatformDto? GetPlatformById(long platformId) =>
        GetSnapshot().PlatformsById.GetValueOrDefault(platformId);

    public CategoryDto? GetCategoryById(long categoryId) =>
        GetSnapshot().CategoriesById.GetValueOrDefault(categoryId);

    private ReferenceSnapshot GetSnapshot()
    {
        if (memoryCache.TryGetValue(SnapshotCacheKey, out ReferenceSnapshot? snapshot) && snapshot is not null)
        {
            return snapshot;
        }

        // Fallback if accessed before warmup completes
        return BuildSnapshot([], [], []);
    }

    private static ReferenceSnapshot BuildSnapshot(
        IReadOnlyList<BankDto> banks,
        IReadOnlyList<PlatformDto> platforms,
        IReadOnlyList<CategoryDto> categories)
    {
        return new ReferenceSnapshot(
            banks,
            banks.ToFrozenDictionary(b => b.BankId),
            platforms,
            platforms.ToFrozenDictionary(p => p.PlatformId),
            categories,
            categories.ToFrozenDictionary(c => c.CategoryId));
    }

    private async Task MirrorToRedisIfEnabledAsync(
        IReadOnlyList<BankDto> banks,
        IReadOnlyList<PlatformDto> platforms,
        IReadOnlyList<CategoryDto> categories,
        CancellationToken cancellationToken)
    {
        if (!cacheOptions.Value.UseRedis || distributedCache is null)
        {
            return;
        }

        await distributedCache.SetStringAsync(RedisBanksKey, JsonSerializer.Serialize(banks), cancellationToken);
        await distributedCache.SetStringAsync(RedisPlatformsKey, JsonSerializer.Serialize(platforms), cancellationToken);
        await distributedCache.SetStringAsync(RedisCategoriesKey, JsonSerializer.Serialize(categories), cancellationToken);
    }
}
