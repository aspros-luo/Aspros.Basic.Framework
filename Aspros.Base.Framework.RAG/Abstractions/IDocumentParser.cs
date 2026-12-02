namespace Aspros.Base.Framework.RAG.Abstractions;

/// <summary>
/// Extracts readable, source-aware sections from a stored document stream.
/// Implementations must leave the supplied stream open and must not execute embedded code.
/// </summary>
public interface IDocumentParser
{
    Task<ParsedDocument> ParseAsync(
        Stream content,
        string mediaType,
        CancellationToken cancellationToken = default);
}
