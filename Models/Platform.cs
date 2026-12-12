namespace RewardMax.Api.Models;

public sealed class Platform
{
    public long PlatformId { get; set; }
    public string PlatformName { get; set; } = string.Empty;
    public string? PlatformImageUrl { get; set; }

    public ICollection<PlatformCategory> PlatformCategories { get; set; } = [];
    public ICollection<UserPlatformPreference> UserPreferences { get; set; } = [];
    public ICollection<Offer> Offers { get; set; } = [];
}
