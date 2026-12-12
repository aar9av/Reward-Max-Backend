using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/cards")]
public sealed class CardsController(
    RewardMaxDbContext dbContext,
    IReferenceDataCacheService cacheService,
    IFuzzyMatchService fuzzyMatchService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CardDto>>> SearchCards(
        [FromQuery] string? q = null,
        [FromQuery] long? bankId = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Cards
            .AsNoTracking()
            .Include(c => c.Bank)
            .AsQueryable();

        if (bankId.HasValue)
        {
            query = query.Where(c => c.BankId == bankId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.CardName, pattern) ||
                EF.Functions.ILike(c.Bank.BankName, pattern));
        }

        var cards = await query
            .OrderBy(c => c.Bank.BankName)
            .ThenBy(c => c.CardName)
            .Select(c => new CardDto(
                c.CardId,
                c.CardName,
                c.BankId,
                c.Bank.BankName,
                c.Bank.BankLogoUrl,
                c.CardThemeColor))
            .ToListAsync(cancellationToken);

        return Ok(cards);
    }

    [HttpPost]
    [EnableRateLimiting("CatalogMutationPolicy")]
    public async Task<ActionResult<CardDto>> CreateCard(
        [FromBody] CreateCardRequest request,
        CancellationToken cancellationToken)
    {
        var bank = cacheService.GetBankById(request.BankId);
        if (bank is null)
        {
            return BadRequest(new { error = $"Bank with ID {request.BankId} does not exist." });
        }

        var duplicateCheck = await fuzzyMatchService.CheckDuplicateCardAsync(
            request.BankId,
            request.CardName,
            cancellationToken);

        if (duplicateCheck.IsDuplicate)
        {
            return Conflict(new
            {
                error = "A matching card already exists.",
                stage = duplicateCheck.DetectionStage,
                matchedCardId = duplicateCheck.MatchedId,
                matchedCardName = duplicateCheck.MatchedName
            });
        }

        var normalizedName = string.Join(' ', request.CardName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var entity = new Card
        {
            CardName = normalizedName,
            BankId = request.BankId,
            CardThemeColor = request.CardThemeColor
        };

        dbContext.Cards.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var dto = new CardDto(
            entity.CardId,
            entity.CardName,
            bank.BankId,
            bank.BankName,
            bank.BankLogoUrl,
            entity.CardThemeColor);

        return CreatedAtAction(nameof(SearchCards), new { q = dto.CardName }, dto);
    }
}
