using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Services;

/// <summary>
/// Two-stage data sanitization pipeline:
/// Stage 1: Database fuzzy search (ILIKE + PostgreSQL Levenshtein distance).
/// Stage 2: Only when Stage 1 finds no match, call Gemini AI to check semantic duplication (True/False).
/// </summary>
public sealed class FuzzyMatchService(
    RewardMaxDbContext dbContext,
    IGeminiService geminiService,
    ILogger<FuzzyMatchService> logger) : IFuzzyMatchService
{
    public async Task<FuzzyDuplicateCheckResult> CheckDuplicateBankAsync(
        string bankName,
        CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(bankName);
        var likePattern = $"%{normalized}%";
        var maxDistance = ComputeLevenshteinThreshold(normalized.Length);

        var dbMatch = await dbContext.Banks
            .FromSqlInterpolated($"""
                SELECT bank_id, bank_name, bank_logo_url
                FROM banks
                WHERE bank_name ILIKE {likePattern}
                   OR levenshtein(LOWER(bank_name), LOWER({normalized})) <= {maxDistance}
                ORDER BY levenshtein(LOWER(bank_name), LOWER({normalized})) ASC
                LIMIT 1
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (dbMatch is not null)
        {
            return new FuzzyDuplicateCheckResult(true, dbMatch.BankName, dbMatch.BankId, "DatabaseFuzzyMatch");
        }

        var existingBankNames = await dbContext.Banks
            .AsNoTracking()
            .Select(b => b.BankName)
            .ToListAsync(cancellationToken);

        if (existingBankNames.Count > 0)
        {
            logger.LogInformation("No DB fuzzy match for bank '{BankName}'; invoking Gemini AI duplicate check.", normalized);
            var aiDuplicate = await geminiService.IsDuplicateEntityAsync("issuing bank", normalized, existingBankNames, cancellationToken);
            if (aiDuplicate)
            {
                return new FuzzyDuplicateCheckResult(true, null, null, "GeminiSemanticMatch");
            }
        }

        return new FuzzyDuplicateCheckResult(false, null, null, "NoDuplicate");
    }

    public async Task<FuzzyDuplicateCheckResult> CheckDuplicatePlatformAsync(
        string platformName,
        CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(platformName);
        var likePattern = $"%{normalized}%";
        var maxDistance = ComputeLevenshteinThreshold(normalized.Length);

        var dbMatch = await dbContext.Platforms
            .FromSqlInterpolated($"""
                SELECT platform_id, platform_name, platform_image_url
                FROM platforms
                WHERE platform_name ILIKE {likePattern}
                   OR levenshtein(LOWER(platform_name), LOWER({normalized})) <= {maxDistance}
                ORDER BY levenshtein(LOWER(platform_name), LOWER({normalized})) ASC
                LIMIT 1
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (dbMatch is not null)
        {
            return new FuzzyDuplicateCheckResult(true, dbMatch.PlatformName, dbMatch.PlatformId, "DatabaseFuzzyMatch");
        }

        var existingPlatformNames = await dbContext.Platforms
            .AsNoTracking()
            .Select(p => p.PlatformName)
            .ToListAsync(cancellationToken);

        if (existingPlatformNames.Count > 0)
        {
            logger.LogInformation("No DB fuzzy match for platform '{PlatformName}'; invoking Gemini AI duplicate check.", normalized);
            var aiDuplicate = await geminiService.IsDuplicateEntityAsync("merchant platform", normalized, existingPlatformNames, cancellationToken);
            if (aiDuplicate)
            {
                return new FuzzyDuplicateCheckResult(true, null, null, "GeminiSemanticMatch");
            }
        }

        return new FuzzyDuplicateCheckResult(false, null, null, "NoDuplicate");
    }

    public async Task<FuzzyDuplicateCheckResult> CheckDuplicateCardAsync(
        long bankId,
        string cardName,
        CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(cardName);
        var likePattern = $"%{normalized}%";
        var maxDistance = ComputeLevenshteinThreshold(normalized.Length);

        var dbMatch = await dbContext.Cards
            .FromSqlInterpolated($"""
                SELECT card_id, card_name, bank_id, card_theme_color
                FROM cards
                WHERE bank_id = {bankId}
                  AND (
                    card_name ILIKE {likePattern}
                    OR levenshtein(LOWER(card_name), LOWER({normalized})) <= {maxDistance}
                  )
                ORDER BY levenshtein(LOWER(card_name), LOWER({normalized})) ASC
                LIMIT 1
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (dbMatch is not null)
        {
            return new FuzzyDuplicateCheckResult(true, dbMatch.CardName, dbMatch.CardId, "DatabaseFuzzyMatch");
        }

        // Stage 2: Fallback to Gemini AI only when DB fuzzy matching found no candidates
        var existingCardNames = await dbContext.Cards
            .AsNoTracking()
            .Where(c => c.BankId == bankId)
            .Select(c => c.CardName)
            .ToListAsync(cancellationToken);

        if (existingCardNames.Count > 0)
        {
            logger.LogInformation("No DB fuzzy match for card '{CardName}'; invoking Gemini AI duplicate check.", normalized);
            var aiDuplicate = await geminiService.IsDuplicateEntityAsync("credit card", normalized, existingCardNames, cancellationToken);
            if (aiDuplicate)
            {
                return new FuzzyDuplicateCheckResult(true, null, null, "GeminiSemanticMatch");
            }
        }

        return new FuzzyDuplicateCheckResult(false, null, null, "NoDuplicate");
    }

    public async Task<FuzzyDuplicateCheckResult> CheckDuplicateCategoryAsync(
        string categoryName,
        CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(categoryName);
        var likePattern = $"%{normalized}%";
        var maxDistance = ComputeLevenshteinThreshold(normalized.Length);

        var dbMatch = await dbContext.Categories
            .FromSqlInterpolated($"""
                SELECT category_id, category_name, category_image_url
                FROM categories
                WHERE category_name ILIKE {likePattern}
                   OR levenshtein(LOWER(category_name), LOWER({normalized})) <= {maxDistance}
                ORDER BY levenshtein(LOWER(category_name), LOWER({normalized})) ASC
                LIMIT 1
                """)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (dbMatch is not null)
        {
            return new FuzzyDuplicateCheckResult(true, dbMatch.CategoryName, dbMatch.CategoryId, "DatabaseFuzzyMatch");
        }

        // Stage 2: Fallback to Gemini AI only when DB fuzzy matching found no candidates
        var existingCategoryNames = await dbContext.Categories
            .AsNoTracking()
            .Select(c => c.CategoryName)
            .ToListAsync(cancellationToken);

        if (existingCategoryNames.Count > 0)
        {
            logger.LogInformation("No DB fuzzy match for category '{CategoryName}'; invoking Gemini AI duplicate check.", normalized);
            var aiDuplicate = await geminiService.IsDuplicateEntityAsync("spending category", normalized, existingCategoryNames, cancellationToken);
            if (aiDuplicate)
            {
                return new FuzzyDuplicateCheckResult(true, null, null, "GeminiSemanticMatch");
            }
        }

        return new FuzzyDuplicateCheckResult(false, null, null, "NoDuplicate");
    }

    private static string Normalize(string input) =>
        string.Join(' ', input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static int ComputeLevenshteinThreshold(int length) =>
        length switch
        {
            <= 4 => 1,
            <= 10 => 2,
            _ => 3
        };
}
