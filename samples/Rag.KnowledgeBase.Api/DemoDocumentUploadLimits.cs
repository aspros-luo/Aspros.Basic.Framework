using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Applies request-level limits before multipart form parsing starts.
/// The file-section limit is configured through FormOptions in Program.cs.
/// </summary>
public static class DemoDocumentUploadLimits
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    private const long MultipartOverheadBytes = 64 * 1024;

    public static void Apply(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var feature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is not null && !feature.IsReadOnly)
        {
            // Allow bounded multipart headers and boundaries in addition to the
            // maximum file payload. FormOptions separately caps the file section.
            feature.MaxRequestBodySize = MaxFileBytes + MultipartOverheadBytes;
        }
    }
}
