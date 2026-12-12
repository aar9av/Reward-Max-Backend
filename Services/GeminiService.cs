using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using RewardMax.Api.DTOs;
using RewardMax.Api.Options;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Services;

public sealed class GeminiService(
    HttpClient httpClient,
    IOptions<GeminiOptions> options,
    ILogger<GeminiService> logger) : IGeminiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> IsDuplicateEntityAsync(
        string entityType,
        string candidateName,
        IReadOnlyList<string> existingNames,
        CancellationToken cancellationToken = default)
    {
        if (existingNames.Count == 0)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(options.Value.ApiKey) ||
            options.Value.ApiKey.StartsWith("your-", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Gemini ApiKey is not configured; skipping AI duplicate validation for {EntityType}.", entityType);
            return false;
        }

        var prompt =
            $"You are a strict data deduplication validator for a credit card rewards catalog.\n" +
            $"Entity type: {entityType}\n" +
            $"User input: \"{candidateName}\"\n" +
            $"Existing entries: {JsonSerializer.Serialize(existingNames)}\n\n" +
            $"Determine if the user input refers to the same {entityType} (including abbreviations, spacing differences, or semantic equivalents) as any existing entry.\n" +
            $"Reply with ONLY one word: True or False.";

        var text = await GenerateContentAsync(prompt, expectJson: false, cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var cleaned = text.Trim().Trim('.', '"', '\'');
        return cleaned.Equals("True", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<GeminiOfferCandidate>> FetchLatestOffersAsync(
        string categoryName,
        IReadOnlyList<PlatformDto> preferredPlatforms,
        IReadOnlyList<UserCardDto> ownedCards,
        CancellationToken cancellationToken = default)
    {
        if (preferredPlatforms.Count == 0 || ownedCards.Count == 0)
        {
            return [];
        }

        if (string.IsNullOrWhiteSpace(options.Value.ApiKey) ||
            options.Value.ApiKey.StartsWith("your-", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Gemini ApiKey is not configured; cannot fetch live offers.");
            throw new AiServiceUnavailableException("AI offer service is currently unavailable.");
        }

        var platformPayload = preferredPlatforms.Select(p => new { p.PlatformId, p.PlatformName });
        var cardPayload = ownedCards.Select(c => new { c.CardId, c.CardName, c.BankName });

        var prompt =
            $"Find the best current credit card reward/discount offers for spending category \"{categoryName}\".\n" +
            $"Only use the exact platformId values from this list: {JsonSerializer.Serialize(platformPayload)}\n" +
            $"Only use the exact cardId values from this list: {JsonSerializer.Serialize(cardPayload)}\n\n" +
            $"Return a JSON array of objects with fields:\n" +
            $"- cardId (integer)\n" +
            $"- platformId (integer)\n" +
            $"- discountDetails (concise string describing cashback/discount/reward points)\n" +
            $"- sourceUrl (string URL to official bank/merchant offer page, or null)\n" +
            $"Only include combinations where a relevant offer exists. Do not invent IDs.";

        var rawJson = await GenerateContentAsync(prompt, expectJson: true, cancellationToken, throwOnError: true);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return [];
        }

        try
        {
            var cleanedJson = StripMarkdownCodeFence(rawJson);
            var parsed = JsonSerializer.Deserialize<List<GeminiOfferWireModel>>(cleanedJson, JsonOptions);
            if (parsed is null)
            {
                return [];
            }

            var validCardIds = ownedCards.Select(c => c.CardId).ToHashSet();
            var validPlatformIds = preferredPlatforms.Select(p => p.PlatformId).ToHashSet();

            return parsed
                .Where(item =>
                    validCardIds.Contains(item.CardId) &&
                    validPlatformIds.Contains(item.PlatformId) &&
                    !string.IsNullOrWhiteSpace(item.DiscountDetails))
                .Select(item => new GeminiOfferCandidate(
                    item.CardId,
                    item.PlatformId,
                    item.DiscountDetails.Trim(),
                    string.IsNullOrWhiteSpace(item.SourceUrl) ? null : item.SourceUrl.Trim()))
                .ToList();
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Failed to parse Gemini offers JSON payload: {Payload}", rawJson);
            return [];
        }
    }

    public async Task<string?> ResolveLogoUrlAsync(
        string entityType,
        string entityName,
        string? contextHint = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey) ||
            options.Value.ApiKey.StartsWith("your-", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var hintLine = string.IsNullOrWhiteSpace(contextHint)
            ? string.Empty
            : $"Context: {contextHint.Trim()}\n";

        var prompt =
            $"What is the primary official website domain name for the {entityType} \"{entityName}\" (e.g. \"hdfcbank.com\", \"sliceit.com\", \"ownly.food\", \"zomato.com\")?\n" +
            hintLine +
            $"Reply with ONLY the bare domain name (no https://, no path, no extra words). If unknown, reply with ONLY \"unknown\".";

        var rawDomain = await GenerateContentAsync(prompt, expectJson: false, cancellationToken);
        if (string.IsNullOrWhiteSpace(rawDomain))
        {
            return null;
        }

        var domain = rawDomain
            .Trim()
            .Trim('.', '"', '\'', '`')
            .Replace("https://", "", StringComparison.OrdinalIgnoreCase)
            .Replace("http://", "", StringComparison.OrdinalIgnoreCase)
            .Split('/')[0]
            .Trim()
            .ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(domain) ||
            domain == "unknown" ||
            !domain.Contains('.'))
        {
            return null;
        }

        var candidates = new[]
        {
            $"https://t2.gstatic.com/faviconV2?client=SOCIAL&type=FAVICON&fallback_opts=TYPE,SIZE,URL&url=https://www.{domain}&size=128",
            $"https://t2.gstatic.com/faviconV2?client=SOCIAL&type=FAVICON&fallback_opts=TYPE,SIZE,URL&url=https://{domain}&size=128",
            $"https://www.google.com/s2/favicons?domain={domain}&sz=128"
        };

        foreach (var candidate in candidates)
        {
            if (await IsReachableImageAsync(candidate, cancellationToken))
            {
                return candidate;
            }
        }

        return candidates[2];
    }

    public async Task<IReadOnlyList<long>> ResolvePlatformCategoryIdsAsync(
        string platformName,
        IReadOnlyList<CategoryDto> existingCategories,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        if (existingCategories.Count == 0 ||
            string.IsNullOrWhiteSpace(options.Value.ApiKey) ||
            options.Value.ApiKey.StartsWith("your-", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var categoryPayload = existingCategories.Select(c => new { c.CategoryId, c.CategoryName });
        var descLine = string.IsNullOrWhiteSpace(description)
            ? string.Empty
            : $"Platform description: \"{description.Trim()}\"\n";

        var prompt =
            $"You categorize Indian and global consumer platforms into spending categories.\n" +
            $"Platform: \"{platformName}\"\n" +
            descLine +
            $"Available categories: {JsonSerializer.Serialize(categoryPayload)}\n\n" +
            $"Select ALL truly relevant categoryId integers (typically 1 to 3) from the available list. " +
            $"For example, food delivery platforms belong to Dining & Food Delivery (not Online Shopping); quick-commerce apps belong to Groceries & Quick Commerce.\n" +
            $"Return ONLY a JSON array of integer categoryId values. Do not invent IDs. Example: [3]";

        var rawJson = await GenerateContentAsync(prompt, expectJson: true, cancellationToken);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return [];
        }

        try
        {
            var cleaned = StripMarkdownCodeFence(rawJson);
            var parsed = JsonSerializer.Deserialize<List<long>>(cleaned, JsonOptions);
            if (parsed is null)
            {
                return [];
            }

            var validIds = existingCategories.Select(c => c.CategoryId).ToHashSet();
            return parsed.Where(validIds.Contains).Distinct().ToList();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Failed to parse Gemini category IDs for platform '{PlatformName}': {Payload}", platformName, rawJson);
            return [];
        }
    }

    private async Task<bool> IsReachableImageAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            return mediaType is not null && mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private async Task<string?> GenerateContentAsync(
        string prompt,
        bool expectJson,
        CancellationToken cancellationToken,
        bool throwOnError = false)
    {
        var cfg = options.Value;
        var endpoint = $"{cfg.BaseUrl.TrimEnd('/')}/models/{cfg.Model}:generateContent?key={Uri.EscapeDataString(cfg.ApiKey)}";

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[] { new { text = prompt } }
                }
            },
            generationConfig = expectJson
                ? new { temperature = 0.2, responseMimeType = "application/json" }
                : new { temperature = 0.0, responseMimeType = "text/plain" }
        };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(endpoint, payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errBody = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning("Gemini API returned {StatusCode}: {Body}", response.StatusCode, errBody);
                if (throwOnError)
                {
                    throw new AiServiceUnavailableException("AI offer service is temporarily unavailable. Please try again shortly.");
                }
                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<GeminiGenerateResponse>(JsonOptions, cancellationToken);
            return result?.Candidates?
                .FirstOrDefault()?
                .Content?
                .Parts?
                .FirstOrDefault()?
                .Text;
        }
        catch (Exception ex) when (throwOnError && ex is not AiServiceUnavailableException and not OperationCanceledException)
        {
            logger.LogError(ex, "Gemini API request failed.");
            throw new AiServiceUnavailableException("Unable to reach AI offer service right now. Please try again shortly.", ex);
        }
    }

    private static string StripMarkdownCodeFence(string input)
    {
        var trimmed = input.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstNewline = trimmed.IndexOf('\n');
        var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewline >= 0 && lastFence > firstNewline)
        {
            return trimmed[(firstNewline + 1)..lastFence].Trim();
        }
        return trimmed;
    }

    private sealed class GeminiGenerateResponse
    {
        [JsonPropertyName("candidates")]
        public List<GeminiCandidate>? Candidates { get; set; }
    }

    private sealed class GeminiCandidate
    {
        [JsonPropertyName("content")]
        public GeminiContent? Content { get; set; }
    }

    private sealed class GeminiContent
    {
        [JsonPropertyName("parts")]
        public List<GeminiPart>? Parts { get; set; }
    }

    private sealed class GeminiPart
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }

    private sealed class GeminiOfferWireModel
    {
        public long CardId { get; set; }
        public long PlatformId { get; set; }
        public string DiscountDetails { get; set; } = string.Empty;
        public string? SourceUrl { get; set; }
    }
}
