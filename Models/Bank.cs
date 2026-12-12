namespace RewardMax.Api.Models;

public sealed class Bank
{
    public long BankId { get; set; }
    public string BankName { get; set; } = string.Empty;
    public string? BankLogoUrl { get; set; }

    public ICollection<Card> Cards { get; set; } = [];
}
