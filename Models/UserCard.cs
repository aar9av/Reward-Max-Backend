namespace RewardMax.Api.Models;

public sealed class UserCard
{
    public long UserId { get; set; }
    public long CardId { get; set; }
    public decimal? CreditLimit { get; set; }

    public User User { get; set; } = null!;
    public Card Card { get; set; } = null!;
}
