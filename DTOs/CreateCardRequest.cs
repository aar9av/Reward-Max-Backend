using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class CreateCardRequest
{
    [Required, MinLength(2), MaxLength(150)]
    public string CardName { get; init; } = string.Empty;

    [Range(1, long.MaxValue)]
    public long BankId { get; init; }

    [RegularExpression("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$", ErrorMessage = "CardThemeColor must be a valid hex color.")]
    public string CardThemeColor { get; init; } = "#1E1E2E";
}
