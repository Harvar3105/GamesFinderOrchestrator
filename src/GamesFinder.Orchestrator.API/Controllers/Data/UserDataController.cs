using GamesFinder.Orchestrator.API.Authorization;
using GamesFinder.Orchestrator.API.Controllers.Contracts.UserData;
using GamesFinder.Orchestrator.Domain.Classes.Entities;
using GamesFinder.Orchestrator.Domain.Interfaces.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GamesFinder.Orchestrator.API.Controllers.Data;

// TODO: Create a service for linking the user's Steam account (Steam OpenID) and a cron job for periodic wishlist sync
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class UserDataController : ControllerBase
{
  private readonly ILogger<UserDataController> _logger;
  private readonly IUserDataRepository _repo;
  private readonly IUserAccountRepository _userAccountRepository;

  public UserDataController(ILogger<UserDataController> logger, IUserDataRepository repo,
    IUserAccountRepository userAccountRepository)
  {
    _logger = logger;
    _repo = repo;
    _userAccountRepository = userAccountRepository;
  }

  [HttpGet("userData")]
  public async Task<IActionResult> GetUserDataAsync()
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    try
    {
      var userData = await _repo.GetByIdAsync(userId) ?? new UserData(userId);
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
  public async Task<IActionResult> HideGameAsync(long steamAppId)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    var updated = await _repo.HideGameAsync(userId, steamAppId);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  [HttpDelete("hiddenGames")]
  public async Task<IActionResult> UnhideGameAsync(long steamAppId)
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    var updated = await _repo.UnhideGameAsync(userId, steamAppId);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  [HttpDelete("steamAccount")]
  public async Task<IActionResult> UnlinkSteamAccountAsync()
  {
    if (!User.TryGetUserId(out var userId)) return Unauthorized();

    var updated = await _repo.UnlinkSteamAccountAsync(userId);
    if (!updated) return Problem("An error occurred while processing your request.");
    return NoContent();
  }

  // Removes all project data of the user, the profile picture included.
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
}
