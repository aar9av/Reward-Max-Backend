namespace RewardMax.Api.Options;

public sealed class CacheOptions
{
    public const string SectionName = "Cache";
    public bool UseRedis { get; set; }
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";
    public int CatalogMutationPermitLimit { get; set; } = 5;
    public int CatalogMutationWindowSeconds { get; set; } = 60;
}

public sealed class CleanupJobOptions
{
    public const string SectionName = "CleanupJob";
    public int RunAtUtcHour { get; set; } = 0;
    public int RunAtUtcMinute { get; set; } = 0;
    public string CronSecret { get; set; } = string.Empty;
}
