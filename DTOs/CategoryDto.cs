namespace RewardMax.Api.DTOs;

public sealed record CategoryDto(
    long CategoryId,
    string CategoryName,
    string? CategoryImageUrl);
