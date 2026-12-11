using GamesFinder.Orchestrator.Domain.Classes.ProfilePictures;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace GamesFinder.Orchestrator.API.Filters;

// Lowers the request body and multipart limits to ProfilePicture:MaxSizeBytes before the form is read.
public class ProfilePictureUploadLimitFilter(IOptions<ProfilePictureOptions> options) : IResourceFilter
{
  // Room for multipart boundaries and part headers on top of the file itself.
  private const long MultipartOverheadBytes = 16 * 1024;

  private readonly ProfilePictureOptions _options = options.Value;

  public void OnResourceExecuting(ResourceExecutingContext context)
  {
    var features = context.HttpContext.Features;
    var limit = _options.MaxSizeBytes + MultipartOverheadBytes;

    var bodySizeFeature = features.Get<IHttpMaxRequestBodySizeFeature>();
    if (bodySizeFeature is { IsReadOnly: false })
      bodySizeFeature.MaxRequestBodySize = limit;

    var formFeature = features.Get<IFormFeature>();
    if (formFeature?.Form is null)
      features.Set<IFormFeature>(new FormFeature(context.HttpContext.Request, new FormOptions { MultipartBodyLengthLimit = limit }));
  }

  public void OnResourceExecuted(ResourceExecutedContext context)
  {
  }
}
