using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class CreatePlatformRequest
{
    [Required, MinLength(2), MaxLength(150)]
    public string PlatformName { get; init; } = string.Empty;

    [MaxLength(2048)]
    public string? PlatformImageUrl { get; init; }

    [MaxLength(300)]
    public string? Description { get; init; }
}
