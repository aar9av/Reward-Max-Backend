using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class CreateBankRequest
{
    [Required, MinLength(2), MaxLength(150)]
    public string BankName { get; init; } = string.Empty;

    [MaxLength(2048)]
    public string? BankLogoUrl { get; init; }
}
