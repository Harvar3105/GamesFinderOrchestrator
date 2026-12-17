using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace GamesFinder.Orchestrator.API.Authorization;

public static class ClaimsPrincipalExtensions
{
  // The user Id is the `sub` of the Identity Server. JwtBearer maps `sub` to ClaimTypes.NameIdentifier unless
  // MapInboundClaims is disabled, so both are checked.
  public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
  {
    var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier) ?? user.FindFirst(JwtRegisteredClaimNames.Sub);
    return Guid.TryParse(userIdClaim?.Value, out userId);
  }
}
