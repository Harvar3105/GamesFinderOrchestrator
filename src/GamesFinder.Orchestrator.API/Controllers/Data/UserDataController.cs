using GamesFinder.Orchestrator.API.Authorization;
using GamesFinder.Orchestrator.API.Controllers.Contracts.UserData;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GamesFinder.Orchestrator.API.Controllers.Data;

// Linked platform accounts are in IntegrationsController.
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class UserDataController : ControllerBase
{
  private readonly ILogger<UserDataController> _logger;
  private readonly IUserDataRepository _repo;
  private readonly IUserAccountRepository _userAccountRepository;
  private readonly IUserWishlistService _wishlistService;
  private readonly IGameRepository _gameRepository;

  public UserDataController(ILogger<UserDataController> logger, IUserDataRepository repo,
    IUserAccountRepository userAccountRepository, IUserWishlistService wishlistService, IGameRepository gameRepository)
  {
    _logger = logger;
    _repo = repo;
    _userAccountRepository = userAccountRepository;
    _wishlistService = wishlistService;
    _gameRepository = gameRepository;
  }

  // Blacklisted wishlist items are left out unless includeBlacklisted is set.
  [HttpGet("userData")]
  public async Task<IActionResult> GetUserDataAsync(bool includeBlacklisted = false)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      var userData = await _repo.GetByIdAsync(userId) ?? new UserData(userId);
      if (!includeBlacklisted) userData.Wishlist.RemoveAll(i => i.IsBlacklisted);
      return Ok(userData);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "💥 Error retrieving user data for user {UserId}", userId);
      return Problem("An error occurred while processing your request.");
    }
  }

  [HttpPut("preferences")]
  public async Task<IActionResult> UpdatePreferencesAsync([FromBody] UpdatePreferencesRequest request)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    var updated = await _repo.UpdatePreferencesAsync(userId, request.PreferredCurrency, request.Region);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  [HttpPost("hiddenGames")]
  public async Task<IActionResult> HideGameAsync(Guid gameId)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    if (!await _gameRepository.ExistsAsync(gameId)) return NotFound();
    var updated = await _repo.HideGameAsync(userId, gameId);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  [HttpDelete("hiddenGames")]
  public async Task<IActionResult> UnhideGameAsync(Guid gameId)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    var updated = await _repo.UnhideGameAsync(userId, gameId);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  // Adds the game manually; also unblocks a blacklisted item.
  [HttpPost("wishlist")]
  public Task<IActionResult> AddToWishlistAsync(Guid gameId, CancellationToken cancellationToken) =>
    ChangeWishlistAsync(gameId, (userId, ct) => _wishlistService.AddAsync(userId, gameId, ct), cancellationToken);

  // Only for items no linked platform has (409 otherwise): blacklist the others.
  [HttpDelete("wishlist")]
  public Task<IActionResult> RemoveFromWishlistAsync(Guid gameId, CancellationToken cancellationToken) =>
    ChangeWishlistAsync(gameId, (userId, ct) => _wishlistService.RemoveAsync(userId, gameId, ct), cancellationToken);

  [HttpPost("wishlist/blacklist")]
  public Task<IActionResult> BlacklistAsync(Guid gameId, CancellationToken cancellationToken) =>
    ChangeWishlistAsync(gameId, (userId, ct) => _wishlistService.BlacklistAsync(userId, gameId, ct), cancellationToken);

  [HttpDelete("wishlist/blacklist")]
  public Task<IActionResult> UnblacklistAsync(Guid gameId, CancellationToken cancellationToken) =>
    ChangeWishlistAsync(gameId, (userId, ct) => _wishlistService.UnblacklistAsync(userId, gameId, ct), cancellationToken);

  // Removes all project data of the user, the integrations and the profile picture included.
  [HttpDelete("userData")]
  public async Task<IActionResult> DeleteUserDataAsync(CancellationToken cancellationToken)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      await _userAccountRepository.DeleteAllUserDataAsync(userId, cancellationToken);
      _logger.LogInformation("✅ User data deleted for user {UserId}", userId);
      return NoContent();
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "💥 Error deleting user data for user {UserId}", userId);
      return Problem("An error occurred while processing your request.");
    }
  }

  private async Task<IActionResult> ChangeWishlistAsync(Guid gameId,
    Func<Guid, CancellationToken, Task<EWishlistChangeResult>> change, CancellationToken cancellationToken)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      return await change(userId, cancellationToken) switch
      {
        EWishlistChangeResult.Done => NoContent(),
        EWishlistChangeResult.NotFound => NotFound(),
        EWishlistChangeResult.GameNotFound => NotFound(),
        EWishlistChangeResult.HasPlatformSources => Problem(
          "The game is on the wishlist of a linked platform and would come back on the next sync; blacklist it instead.",
          statusCode: StatusCodes.Status409Conflict),
        EWishlistChangeResult.Conflict => Problem("The wishlist was changed concurrently; try again.",
          statusCode: StatusCodes.Status409Conflict),
        var result => throw new InvalidOperationException($"Unexpected wishlist change result {result}")
      };
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "💥 Error changing the wishlist of user {UserId} for game {GameId}", userId, gameId);
      return Problem("An error occurred while processing your request.");
    }
  }
}
