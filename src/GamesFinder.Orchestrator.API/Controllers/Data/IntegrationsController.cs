using GamesFinder.Orchestrator.API.Authorization;
using GamesFinder.Orchestrator.API.Controllers.Contracts.Integrations;
using GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GamesFinder.Orchestrator.API.Controllers.Data;

// External platform accounts linked by the caller (user Id from the `sub` claim, as in UserData).
// TODO: Add linking (Steam OpenID) once it is implemented in IUserIntegrationService.
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class IntegrationsController(ILogger<IntegrationsController> logger, IUserIntegrationService integrationService)
  : ControllerBase
{
  [HttpGet]
  public async Task<IActionResult> GetIntegrationsAsync(CancellationToken cancellationToken)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      var integrations = await integrationService.GetAllAsync(userId, cancellationToken);
      return Ok(integrations.Select(IntegrationResponse.From).ToList());
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "💥 Error retrieving integrations of user {UserId}", userId);
      return Problem("An error occurred while processing your request.");
    }
  }

  // The platform wishlist as of the last sync, with the games the catalog does not have (GameId null).
  [HttpGet("{platform}/wishlist")]
  public async Task<IActionResult> GetWishlistAsync(EIntegrationPlatform platform, CancellationToken cancellationToken)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      var integration = await integrationService.GetAsync(userId, platform, cancellationToken);
      if (integration is not IHasWishlist withWishlist) return NotFound();
      return Ok(IntegrationWishlistResponse.From(platform, withWishlist.Wishlist));
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "💥 Error retrieving the {Platform} wishlist of user {UserId}", platform, userId);
      return Problem("An error occurred while processing your request.");
    }
  }

  // Unlinks the platform account and removes the platform from the wishlist; blacklisted items stay.
  [HttpDelete("{platform}")]
  public async Task<IActionResult> UnlinkAsync(EIntegrationPlatform platform, CancellationToken cancellationToken)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      var deleted = await integrationService.UnlinkAsync(userId, platform, cancellationToken);
      if (!deleted) return NotFound();
      logger.LogInformation("✅ {Platform} account unlinked for user {UserId}", platform, userId);
      return NoContent();
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "💥 Error unlinking the {Platform} account of user {UserId}", platform, userId);
      return Problem("An error occurred while processing your request.");
    }
  }

  // Games of the users' platform wishlists that the catalog does not have, the most wished first.
  [HttpGet("missingGames")]
  [Authorize(Roles = UserRoles.AdminOrManager)]
  public async Task<IActionResult> GetMissingGamesAsync([FromQuery] GetMissingGamesRequest request,
    CancellationToken cancellationToken)
  {
    try
    {
      var games = await integrationService.GetMissingGamesAsync(request.Platform!.Value, request.Limit, cancellationToken);
      return Ok(games);
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "💥 Error retrieving missing {Platform} games", request.Platform);
      return Problem("An error occurred while processing your request.");
    }
  }
}
