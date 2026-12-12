using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RewardMax.Api.Data;
using RewardMax.Api.DTOs;
using RewardMax.Api.Models;
using RewardMax.Api.Services.Interfaces;

namespace RewardMax.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/user/cards")]
public sealed class UserWalletController(
    RewardMaxDbContext dbContext,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserCardDto>>> GetMyCards(CancellationToken cancellationToken)
    {
        var cards = await dbContext.UserCards
            .AsNoTracking()
            .Where(uc => uc.UserId == currentUser.UserId)
            .Include(uc => uc.Card)
            .ThenInclude(c => c.Bank)
            .OrderBy(uc => uc.Card.Bank.BankName)
            .ThenBy(uc => uc.Card.CardName)
            .Select(uc => new UserCardDto(
                uc.CardId,
                uc.Card.CardName,
                uc.Card.BankId,
                uc.Card.Bank.BankName,
                uc.Card.CardThemeColor,
                uc.CreditLimit))
            .ToListAsync(cancellationToken);

        return Ok(cards);
    }

    [HttpPost]
    public async Task<ActionResult<UserCardDto>> AddOrUpdateUserCard(
        [FromBody] AddUserCardRequest request,
        CancellationToken cancellationToken)
    {
        var card = await dbContext.Cards
            .AsNoTracking()
            .Include(c => c.Bank)
            .FirstOrDefaultAsync(c => c.CardId == request.CardId, cancellationToken);

        if (card is null)
        {
            return NotFound(new { error = $"Card with ID {request.CardId} was not found." });
        }

        var existing = await dbContext.UserCards
            .FirstOrDefaultAsync(
                uc => uc.UserId == currentUser.UserId && uc.CardId == request.CardId,
                cancellationToken);

        if (existing is null)
        {
            existing = new UserCard
            {
                UserId = currentUser.UserId,
                CardId = request.CardId,
                CreditLimit = request.CreditLimit
            };
            dbContext.UserCards.Add(existing);
        }
        else
        {
            existing.CreditLimit = request.CreditLimit;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new UserCardDto(
            card.CardId,
            card.CardName,
            card.BankId,
            card.Bank.BankName,
            card.CardThemeColor,
            existing.CreditLimit));
    }

    [HttpDelete("{cardId:long}")]
    public async Task<IActionResult> RemoveUserCard(long cardId, CancellationToken cancellationToken)
    {
        var existing = await dbContext.UserCards
            .FirstOrDefaultAsync(
                uc => uc.UserId == currentUser.UserId && uc.CardId == cardId,
                cancellationToken);

        if (existing is null)
        {
            return NotFound();
        }

        dbContext.UserCards.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
