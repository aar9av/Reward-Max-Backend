using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class SyncUserRequest
{
    [MaxLength(2048)]
    public string? ProfilePictureUrl { get; init; }
}
