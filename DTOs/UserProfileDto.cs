namespace RewardMax.Api.DTOs;

public sealed record UserProfileDto(
    long UserId,
    string Uid,
    string? ProfilePictureUrl,
    DateTime CreatedAt);
