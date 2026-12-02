namespace Rag.KnowledgeBase.Api;

public static class DemoDocumentFormats
{
    public static bool TryGetMediaType(string extension, out string mediaType)
    {
        mediaType = extension.ToLowerInvariant() switch
        {
            ".txt" => "text/plain",
            ".md" or ".markdown" => "text/markdown",
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => string.Empty
        };
        return mediaType.Length > 0;
    }
}
