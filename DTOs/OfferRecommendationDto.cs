namespace RewardMax.Api.DTOs;

public sealed record OfferRecommendationDto(
    long OfferId,
    long CategoryId,
    string CategoryName,
    long PlatformId,
    string PlatformName,
    string? PlatformImageUrl,
    long CardId,
    string CardName,
    string BankName,
    string CardThemeColor,
    string DiscountDetails,
    DateTime ExpiryDate,
    string? SourceUrl);
