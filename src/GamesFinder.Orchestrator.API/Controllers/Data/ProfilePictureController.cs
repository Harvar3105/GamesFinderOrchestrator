using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GamesFinder.Orchestrator.API.Authorization;
using GamesFinder.Orchestrator.API.Controllers.Contracts.ProfilePictures;
using GamesFinder.Orchestrator.API.Filters;
using GamesFinder.Orchestrator.Domain.Enums;
using GamesFinder.Orchestrator.Domain.Interfaces.DomainServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace GamesFinder.Orchestrator.API.Controllers.Data;

// The profile picture is stored in the user's UserData (users_data), keyed by the `sub` of the Identity Server.
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ProfilePictureController : ControllerBase
{
  private readonly ILogger<ProfilePictureController> _logger;
  private readonly IProfilePictureService _profilePictureService;

  public ProfilePictureController(ILogger<ProfilePictureController> logger, IProfilePictureService profilePictureService)
  {
    _logger = logger;
    _profilePictureService = profilePictureService;
  }

  [HttpPut]
  [Consumes("multipart/form-data")]
  [TypeFilter<ProfilePictureUploadLimitFilter>]
  [ProducesResponseType<ProfilePictureResponse>(StatusCodes.Status200OK)]
  // TODO: Add a per-user rate limit for uploads.
  public async Task<IActionResult> UploadAsync([FromForm] UploadProfilePictureRequest request, CancellationToken cancellationToken)
  {
    if (!TryGetUserId(out var userId)) return Unauthorized();

    await using var content = request.File.OpenReadStream();
    var result = await _profilePictureService.UploadAsync(userId, content, cancellationToken);

    return result.Error switch
    {
      null => Ok(ProfilePictureResponse.From(result.ProfilePicture!)),
      EProfilePictureUploadError.TooLarge => StatusCode(StatusCodes.Status413PayloadTooLarge, "File is too large!"),
      EProfilePictureUploadError.Empty => BadRequest("File is empty!"),
      EProfilePictureUploadError.UnknownFormat => BadRequest("File is not a supported image!"),
      EProfilePictureUploadError.FormatNotAllowed => BadRequest("Image format is not allowed!"),
      EProfilePictureUploadError.DimensionsOutOfRange => BadRequest("Image dimensions are out of the allowed range!"),
      EProfilePictureUploadError.StorageFailed => Problem("An error occurred while processing your request."),
      _ => throw new InvalidOperationException($"Unhandled upload error {result.Error}.")
    };
  }

  // Anonymous so that the frontend can show pictures in <img> tags, which cannot send a bearer token.
  [HttpGet("{userId:guid}")]
  [AllowAnonymous]
  public async Task<IActionResult> GetAsync(Guid userId, CancellationToken cancellationToken)
  {
    var metadata = await _profilePictureService.GetMetadataAsync(userId, cancellationToken);
    if (metadata is null) return NotFound();

    var entityTag = new EntityTagHeaderValue($"\"{metadata.ContentHash}\"");
    var responseHeaders = Response.GetTypedHeaders();
    responseHeaders.ETag = entityTag;
    responseHeaders.LastModified = new DateTimeOffset(DateTime.SpecifyKind(metadata.UpdatedAt, DateTimeKind.Utc));
    Response.Headers.CacheControl = "public, no-cache";
    Response.Headers.XContentTypeOptions = "nosniff";
    Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";

    var ifNoneMatch = Request.GetTypedHeaders().IfNoneMatch;
    if (ifNoneMatch.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(entityTag, useStrongComparison: false)))
      return StatusCode(StatusCodes.Status304NotModified);

    var picture = await _profilePictureService.GetAsync(userId, cancellationToken);
    if (picture?.Content is null) return NotFound();

    return File(picture.Content, picture.ContentType);
  }

  [HttpDelete]
  public async Task<IActionResult> DeleteAsync(CancellationToken cancellationToken)
  {
    if (!TryGetUserId(out var userId)) return Unauthorized();

    return await _profilePictureService.DeleteAsync(userId, cancellationToken) ? NoContent() : NotFound();
  }

  // Moderation: admins and managers can remove any picture but never replace it, so nobody can put an image
  // on someone else's profile.
  // TODO: Forbid managers to remove pictures of admins and managers; the roles of the target user are known
  // only to the Identity Server.
  [HttpDelete("{userId:guid}")]
  [Authorize(Roles = UserRoles.AdminOrManager)]
  public async Task<IActionResult> DeleteByModeratorAsync(Guid userId, CancellationToken cancellationToken)
  {
    if (!await _profilePictureService.DeleteAsync(userId, cancellationToken)) return NotFound();

    TryGetUserId(out var moderatorId);
    _logger.LogInformation("✅ Profile picture of user {UserId} was deleted by moderator {ModeratorId}", userId, moderatorId);
    return NoContent();
  }

  // JwtBearer maps `sub` to ClaimTypes.NameIdentifier unless MapInboundClaims is disabled
  private bool TryGetUserId(out Guid userId)
  {
    var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier) ?? User.FindFirst(JwtRegisteredClaimNames.Sub);
    return Guid.TryParse(userIdClaim?.Value, out userId);
  }
}
