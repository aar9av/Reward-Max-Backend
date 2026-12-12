namespace RewardMax.Api.DTOs;

public sealed record PlatformDto(
    long PlatformId,
    string PlatformName,
    string? PlatformImageUrl);
