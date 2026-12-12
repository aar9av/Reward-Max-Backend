namespace RewardMax.Api.Models;

public sealed class Card
{
    public long CardId { get; set; }
    public string CardName { get; set; } = string.Empty;
    public long BankId { get; set; }
    public string CardThemeColor { get; set; } = "#1E1E2E";

    public Bank Bank { get; set; } = null!;
    public ICollection<UserCard> UserCards { get; set; } = [];
    public ICollection<Offer> Offers { get; set; } = [];
}
