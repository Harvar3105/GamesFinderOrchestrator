namespace GamesFinder.Orchestrator.Domain.Enums;

// The region where a product (key) can be activated. Coarse on purpose: key sellers use regions, not countries.
// TODO: Map the ISO country code of UserData.Region to the regions that suit the user (Global always does).
public enum ERegion
{
  Unknown,
  Global,
  Europe,
  NorthAmerica,
  LatinAmerica,
  RuCis,
  Asia,
  Other
}
