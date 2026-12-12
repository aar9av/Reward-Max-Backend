namespace RewardMax.Api.Models;

public sealed class Offer
{
    public long OfferId { get; set; }
    public long CategoryId { get; set; }
    public long PlatformId { get; set; }
    public long CardId { get; set; }
    public string DiscountDetails { get; set; } = string.Empty;
    public DateTime ExpiryDate { get; set; }
    public string? SourceUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Category Category { get; set; } = null!;
    public Platform Platform { get; set; } = null!;
    public Card Card { get; set; } = null!;
}
