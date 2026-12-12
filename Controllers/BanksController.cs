using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/banks")]
public sealed class BanksController(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService cacheService,
    IFuzzyMatchService fuzzyMatchService,
    IGeminiService geminiService) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("CatalogMutationPolicy")]
    public async Task<ActionResult<BankDto>> CreateBank(
        [FromBody] CreateBankRequest request,
        CancellationToken cancellationToken)
    {
        var duplicateCheck = await fuzzyMatchService.CheckDuplicateBankAsync(
            request.BankName,
            cancellationToken);

        if (duplicateCheck.IsDuplicate)
        {
            return Conflict(new
            {
                error = "A matching bank already exists.",
                stage = duplicateCheck.DetectionStage,
                matchedBankId = duplicateCheck.MatchedId,
                matchedBankName = duplicateCheck.MatchedName
            });
        }

        var normalizedName = string.Join(' ', request.BankName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var logoUrl = string.IsNullOrWhiteSpace(request.BankLogoUrl)
            ? await geminiService.ResolveLogoUrlAsync("issuing bank", normalizedName, null, cancellationToken)
            : request.BankLogoUrl.Trim();

        var entity = new Bank
        {
            BankName = normalizedName,
            BankLogoUrl = logoUrl
        };

        dbContext.Banks.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        await cacheService.RefreshBanksAsync(cancellationToken);

        var dto = new BankDto(entity.BankId, entity.BankName, entity.BankLogoUrl);
        return Created("/api/banks", dto);
    }
}
