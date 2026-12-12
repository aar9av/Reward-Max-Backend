using RewardMax.Api.DTOs;

namespace RewardMax.Api.Services.Interfaces;

public sealed class AiServiceUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed record FuzzyDuplicateCheckResult(
    bool IsDuplicate,
    string? MatchedName,
    long? MatchedId,
    string DetectionStage);

public sealed record GeminiOfferCandidate(
    long CardId,
    long PlatformId,
    string DiscountDetails,
    string? SourceUrl);

public interface IGeminiService
{
    Task<bool> IsDuplicateEntityAsync(
        string entityType,
        string candidateName,
        IReadOnlyList<string> existingNames,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GeminiOfferCandidate>> FetchLatestOffersAsync(
        string categoryName,
        IReadOnlyList<PlatformDto> preferredPlatforms,
        IReadOnlyList<UserCardDto> ownedCards,
        CancellationToken cancellationToken = default);

    Task<string?> ResolveLogoUrlAsync(
        string entityType,
        string entityName,
        string? contextHint = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<long>> ResolvePlatformCategoryIdsAsync(
        string platformName,
        IReadOnlyList<CategoryDto> existingCategories,
        string? description = null,
        CancellationToken cancellationToken = default);
}

public interface IFuzzyMatchService
{
    Task<FuzzyDuplicateCheckResult> CheckDuplicateBankAsync(
        string bankName,
        CancellationToken cancellationToken = default);

    Task<FuzzyDuplicateCheckResult> CheckDuplicatePlatformAsync(
        string platformName,
        CancellationToken cancellationToken = default);

    Task<FuzzyDuplicateCheckResult> CheckDuplicateCardAsync(
        long bankId,
        string cardName,
        CancellationToken cancellationToken = default);

    Task<FuzzyDuplicateCheckResult> CheckDuplicateCategoryAsync(
        string categoryName,
        CancellationToken cancellationToken = default);
}

public interface IRecommendationService
{
    Task<RecommendationsResponseDto?> GetRecommendationsAsync(
        long userId,
        long categoryId,
        CancellationToken cancellationToken = default);
}
