namespace RewardMax.Api.DTOs;

public sealed record UserCardDto(
    long CardId,
    string CardName,
    long BankId,
    string BankName,
    string CardThemeColor,
    decimal? CreditLimit);
