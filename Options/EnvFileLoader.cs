using Microsoft.Extensions.Configuration;

namespace RewardMax.Api.Options;

/// <summary>
/// Loads shared secrets from Reward_Max/User_Secrets/.env (for local development)
/// and maps flat DB_*/FIREBASE_*/GEMINI_* process environment variables (for Docker/cloud)
/// into ASP.NET Core configuration keys.
/// </summary>
public static class EnvFileLoader
{
    private static readonly string[] SupportedFlatKeys =
    [
        "DB_HOST",
        "DB_PORT",
        "DB_NAME",
        "DB_USERNAME",
        "DB_PASSWORD",
        "DB_SSL_MODE",
        "DB_CHANNEL_BINDING",
        "FIREBASE_PROJECT_ID",
        "GEMINI_API_KEY",
        "GEMINI_MODEL",
        "CACHE_USE_REDIS",
        "REDIS_HOST",
        "REDIS_PORT",
        "CRON_SECRET"
    ];

    public static void AddSharedUserSecretsEnv(this ConfigurationManager configuration, string contentRootPath)
    {
        var raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var envPath = LocateEnvFile(contentRootPath) ?? LocateEnvFile(AppContext.BaseDirectory);
        if (envPath is not null)
        {
            foreach (var rawLine in File.ReadAllLines(envPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                var eqIndex = line.IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                var key = line[..eqIndex].Trim();
                var value = line[(eqIndex + 1)..].Trim();

                if (value.Length >= 2 &&
                    ((value.StartsWith('"') && value.EndsWith('"')) ||
                     (value.StartsWith('\'') && value.EndsWith('\''))))
                {
                    value = value[1..^1];
                }

                raw[key] = value;

                // Populate process env if not explicitly overridden by host environment
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                {
                    Environment.SetEnvironmentVariable(key, value);
                }
            }
        }

        // Overlay flat host/Docker environment variables so cloud containers work without User_Secrets/.env
        foreach (var key in SupportedFlatKeys)
        {
            var envVal = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(envVal))
            {
                raw[key] = envVal.Trim();
            }
        }

        var mapped = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        if (raw.TryGetValue("DB_HOST", out var dbHost) && !string.IsNullOrWhiteSpace(dbHost))
        {
            var port = raw.GetValueOrDefault("DB_PORT", "5432");
            var dbName = raw.GetValueOrDefault("DB_NAME", "reward_max");
            var user = raw.GetValueOrDefault("DB_USERNAME", "postgres");
            var pass = raw.GetValueOrDefault("DB_PASSWORD", "");
            var sslMode = raw.GetValueOrDefault("DB_SSL_MODE", "Require");
            var channelBinding = raw.GetValueOrDefault("DB_CHANNEL_BINDING", "");

            var connStr = $"Host={dbHost};Port={port};Database={dbName};Username={user};Password={pass};SSL Mode={sslMode}";
            if (!string.IsNullOrWhiteSpace(channelBinding))
            {
                connStr += $";Channel Binding={channelBinding}";
            }
            mapped["ConnectionStrings:DefaultConnection"] = connStr;
        }

        if (raw.TryGetValue("FIREBASE_PROJECT_ID", out var firebaseId) && !string.IsNullOrWhiteSpace(firebaseId))
        {
            mapped["Firebase:ProjectId"] = firebaseId;
        }

        if (raw.TryGetValue("GEMINI_API_KEY", out var geminiKey) && !string.IsNullOrWhiteSpace(geminiKey))
        {
            mapped["Gemini:ApiKey"] = geminiKey;
        }

        if (raw.TryGetValue("GEMINI_MODEL", out var geminiModel) && !string.IsNullOrWhiteSpace(geminiModel))
        {
            mapped["Gemini:Model"] = geminiModel;
        }

        if (raw.TryGetValue("CACHE_USE_REDIS", out var useRedis) && !string.IsNullOrWhiteSpace(useRedis))
        {
            mapped["Cache:UseRedis"] = useRedis;
        }

        if (raw.TryGetValue("REDIS_HOST", out var redisHost) && !string.IsNullOrWhiteSpace(redisHost))
        {
            var redisPort = raw.GetValueOrDefault("REDIS_PORT", "6379");
            mapped["ConnectionStrings:Redis"] = $"{redisHost}:{redisPort}";
        }

        if (raw.TryGetValue("CRON_SECRET", out var cronSecret) && !string.IsNullOrWhiteSpace(cronSecret))
        {
            mapped["CleanupJob:CronSecret"] = cronSecret;
        }

        if (mapped.Count > 0)
        {
            configuration.AddInMemoryCollection(mapped);
            // Re-apply environment variables last so container/cloud env vars still win
            configuration.AddEnvironmentVariables();
        }
    }

    private static string? LocateEnvFile(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "User_Secrets", ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
