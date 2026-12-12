namespace RewardMax.Api.Models;

public sealed class User
{
    public long UserId { get; set; }
    public string Uid { get; set; } = string.Empty;
    public string? ProfilePictureUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<UserCard> UserCards { get; set; } = [];
    public ICollection<UserPlatformPreference> PlatformPreferences { get; set; } = [];
}
