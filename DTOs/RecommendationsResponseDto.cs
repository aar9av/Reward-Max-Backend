namespace RewardMax.Api.DTOs;

public sealed record RecommendationsResponseDto(
    long CategoryId,
    string CategoryName,
    bool CacheHit,
    string Source,
    IReadOnlyList<OfferRecommendationDto> Offers,
    string? Message = null);
