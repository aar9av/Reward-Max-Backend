namespace RewardMax.Api.DTOs;

public sealed record CardDto(
    long CardId,
    string CardName,
    long BankId,
    string BankName,
    string? BankLogoUrl,
    string CardThemeColor);
