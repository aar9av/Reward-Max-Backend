using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class AddUserCardRequest
{
    [Range(1, long.MaxValue)]
    public long CardId { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? CreditLimit { get; init; }
}
