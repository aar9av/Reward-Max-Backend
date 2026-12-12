using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class UpdatePlatformPreferencesRequest
{
    [Required]
    public List<PlatformPreferenceItem> Preferences { get; init; } = [];
}
