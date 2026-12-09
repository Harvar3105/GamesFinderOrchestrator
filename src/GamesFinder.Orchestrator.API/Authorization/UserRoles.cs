namespace GamesFinder.Orchestrator.API.Authorization;

// Role names as the Identity Server writes them into the token. Role checks are case-sensitive.
public static class UserRoles
{
  public const string Admin = "ADMIN";
  public const string Manager = "MANAGER";

  // For [Authorize(Roles = ...)]: any of the listed roles.
  public const string AdminOrManager = $"{Admin},{Manager}";
}
