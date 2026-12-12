namespace RewardMax.Api.DTOs;

public sealed record PlatformPreferenceDto(
    long PlatformId,
    string PlatformName,
    string? PlatformImageUrl,
    bool IsPreferred);
