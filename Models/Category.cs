namespace RewardMax.Api.Models;

public sealed class Category
{
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? CategoryImageUrl { get; set; }

    public ICollection<PlatformCategory> PlatformCategories { get; set; } = [];
    public ICollection<Offer> Offers { get; set; } = [];
}
