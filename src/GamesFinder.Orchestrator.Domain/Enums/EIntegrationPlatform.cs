namespace GamesFinder.Orchestrator.Domain.Enums;

// An external platform whose user account can be linked to GamesFinder. Not every activation platform supports an
// integration, so this is separate from EActivationPlatform. The value names are also the discriminators of the
// UserIntegration documents: do not rename them.
public enum EIntegrationPlatform
{
  Steam
}
