namespace RewardMax.Api.DTOs;

public sealed record PlatformCreatedDto(
    long PlatformId,
    string PlatformName,
    string? PlatformImageUrl,
    IReadOnlyList<long> CategoryIds,
    IReadOnlyList<string> CategoryNames);
