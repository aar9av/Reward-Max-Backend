namespace RewardMax.Api.Models;

public sealed class UserPlatformPreference
{
    public long UserId { get; set; }
    public long PlatformId { get; set; }
    public bool IsPreferred { get; set; }

    public User User { get; set; } = null!;
    public Platform Platform { get; set; } = null!;
}
