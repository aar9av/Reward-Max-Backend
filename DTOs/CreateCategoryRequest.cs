using System.ComponentModel.DataAnnotations;

namespace RewardMax.Api.DTOs;

public sealed class CreateCategoryRequest
{
    [Required, MinLength(2), MaxLength(150)]
    public string CategoryName { get; init; } = string.Empty;

    [MaxLength(2048)]
    public string? CategoryImageUrl { get; init; }
}
