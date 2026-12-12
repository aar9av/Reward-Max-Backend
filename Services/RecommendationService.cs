using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Options;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Services;

/// <summary>
/// Implements GET /api/recommendations?category_id={id} with a PostgreSQL TTL Cache + Gemini AI fallback.
/// </summary>
public sealed class RecommendationService(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService referenceCache,
    IGeminiService geminiService,
    IOptions<GeminiOptions> geminiOptions,
    ILogger<RecommendationService> logger) : IRecommendationService
{
    public async Task<RecommendationsResponseDto?> GetRecommendationsAsync(
        long userId,
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = referenceCache.GetCategoryById(categoryId);
        if (category is null)
        {
            return null;
        }

        // 1. Fetch user's preferred platforms and owned cards
        var preferredPlatformIds = await dbContext.UserPlatformPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.IsPreferred)
            .Select(p => p.PlatformId)
            .ToListAsync(cancellationToken);

        var ownedCards = await dbContext.UserCards
            .AsNoTracking()
            .Where(uc => uc.UserId == userId)
            .Include(uc => uc.Card)
            .ThenInclude(c => c.Bank)
            .Select(uc => new UserCardDto(
                uc.CardId,
                uc.Card.CardName,
                uc.Card.BankId,
                uc.Card.Bank.BankName,
                uc.Card.CardThemeColor,
                uc.CreditLimit))
            .ToListAsync(cancellationToken);

        if (preferredPlatformIds.Count == 0 || ownedCards.Count == 0)
        {
            var reason = ownedCards.Count == 0 && preferredPlatformIds.Count == 0
                ? "Add at least one credit card and select preferred platforms to get personalized recommendations."
                : ownedCards.Count == 0
                    ? "Add at least one credit card to your wallet to see recommendations."
                    : "Select at least one preferred platform to see recommendations.";

            return new RecommendationsResponseDto(
                category.CategoryId,
                category.CategoryName,
                CacheHit: true,
                Source: "None",
                Offers: [],
                Message: reason);
        }

        var ownedCardIds = ownedCards.Select(c => c.CardId).ToList();
        var nowUtc = DateTime.UtcNow;

        // 2. Query Offers TTL cache using composite index (category_id, platform_id, expiry_date)
        var cachedOffers = await dbContext.Offers
            .AsNoTracking()
            .Where(o => o.CategoryId == categoryId
                        && preferredPlatformIds.Contains(o.PlatformId)
                        && ownedCardIds.Contains(o.CardId)
                        && o.ExpiryDate > nowUtc)
            .Include(o => o.Platform)
            .Include(o => o.Card)
            .ThenInclude(c => c.Bank)
            .OrderByDescending(o => o.ExpiryDate)
            .Select(o => new OfferRecommendationDto(
                o.OfferId,
                o.CategoryId,
                category.CategoryName,
                o.PlatformId,
                o.Platform.PlatformName,
                o.Platform.PlatformImageUrl,
                o.CardId,
                o.Card.CardName,
                o.Card.Bank.BankName,
                o.Card.CardThemeColor,
                o.DiscountDetails,
                o.ExpiryDate,
                o.SourceUrl))
            .ToListAsync(cancellationToken);

        // 3. Cache hit -> return immediately (0 LLM calls)
        if (cachedOffers.Count > 0)
        {
            return new RecommendationsResponseDto(
                category.CategoryId,
                category.CategoryName,
                CacheHit: true,
                Source: "DatabaseCache",
                Offers: cachedOffers);
        }

        // 4. Cache miss -> invoke Gemini AI for user's preferred platforms & owned cards
        var preferredPlatforms = preferredPlatformIds
            .Select(referenceCache.GetPlatformById)
            .Where(p => p is not null)
            .Cast<PlatformDto>()
            .ToList();

        logger.LogInformation(
            "Offers cache miss for user {UserId}, category {CategoryId}. Calling Gemini AI across {PlatformCount} platforms and {CardCount} cards.",
            userId, categoryId, preferredPlatforms.Count, ownedCards.Count);

        var aiCandidates = await geminiService.FetchLatestOffersAsync(
            category.CategoryName,
            preferredPlatforms,
            ownedCards,
            cancellationToken);

        if (aiCandidates.Count == 0)
        {
            return new RecommendationsResponseDto(
                category.CategoryId,
                category.CategoryName,
                CacheHit: false,
                Source: "GeminiAI",
                Offers: [],
                Message: "No active credit card offers were found for your selected platforms and cards.");
        }

        var ttlHours = Math.Max(1, geminiOptions.Value.OfferTtlHours);
        var expiryDate = nowUtc.AddHours(ttlHours);

        var newOffers = aiCandidates.Select(c => new Offer
        {
            CategoryId = categoryId,
            PlatformId = c.PlatformId,
            CardId = c.CardId,
            DiscountDetails = c.DiscountDetails,
            ExpiryDate = expiryDate,
            SourceUrl = c.SourceUrl,
            CreatedAt = nowUtc
        }).ToList();

        dbContext.Offers.AddRange(newOffers);
        await dbContext.SaveChangesAsync(cancellationToken);

        var cardMap = ownedCards.ToDictionary(c => c.CardId);
        var platformMap = preferredPlatforms.ToDictionary(p => p.PlatformId);

        var responseOffers = newOffers.Select(o =>
        {
            var card = cardMap[o.CardId];
            var platform = platformMap[o.PlatformId];
            return new OfferRecommendationDto(
                o.OfferId,
                o.CategoryId,
                category.CategoryName,
                o.PlatformId,
                platform.PlatformName,
                platform.PlatformImageUrl,
                o.CardId,
                card.CardName,
                card.BankName,
                card.CardThemeColor,
                o.DiscountDetails,
                o.ExpiryDate,
                o.SourceUrl);
        }).ToList();

        return new RecommendationsResponseDto(
            category.CategoryId,
            category.CategoryName,
            CacheHit: false,
            Source: "GeminiAI",
            Offers: responseOffers);
    }
}
