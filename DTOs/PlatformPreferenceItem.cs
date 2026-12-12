using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class PlatformPreferenceItem
{
    [Range(1, long.MaxValue)]
    public long PlatformId { get; init; }

    public bool IsPreferred { get; init; }
}
