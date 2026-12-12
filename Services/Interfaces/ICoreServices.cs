using RewardMax.Api.DTOs;

namespace RewardMax.Api.Services.Interfaces;

public interface IReferenceDataCacheService
{
    Task WarmUpAsync(CancellationToken cancellationToken = default);
    Task RefreshBanksAsync(CancellationToken cancellationToken = default);
    Task RefreshPlatformsAsync(CancellationToken cancellationToken = default);
    Task RefreshCategoriesAsync(CancellationToken cancellationToken = default);

    IReadOnlyList<BankDto> GetBanks();
    IReadOnlyList<PlatformDto> GetPlatforms();
    IReadOnlyList<CategoryDto> GetCategories();

    BankDto? GetBankById(long bankId);
    PlatformDto? GetPlatformById(long platformId);
    CategoryDto? GetCategoryById(long categoryId);
}

public interface ICurrentUserService
{
    long UserId { get; }
    string FirebaseUid { get; }
}
