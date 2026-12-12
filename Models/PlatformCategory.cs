namespace RewardMax.Api.Models;

public sealed class PlatformCategory
{
    public long PlatformId { get; set; }
    public long CategoryId { get; set; }

    public Platform Platform { get; set; } = null!;
    public Category Category { get; set; } = null!;
}
