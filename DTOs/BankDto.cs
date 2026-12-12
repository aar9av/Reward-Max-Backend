namespace RewardMax.Api.DTOs;

public sealed record BankDto(
    long BankId,
    string BankName,
    string? BankLogoUrl);
