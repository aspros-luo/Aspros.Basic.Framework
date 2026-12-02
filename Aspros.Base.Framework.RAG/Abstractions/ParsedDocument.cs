namespace Aspros.Base.Framework.RAG.Abstractions;

/// <summary>
/// Structured text extracted from a document. Each section retains the best source
/// location available from its format so chunking can preserve citations.
/// </summary>
public sealed record ParsedDocument(IReadOnlyList<ParsedDocumentSection> Sections);

/// <param name="Content">Extracted plain text for this section.</param>
/// <param name="PageNumber">One-based PDF page number, when available.</param>
/// <param name="SectionTitle">Heading, worksheet name, or other logical section title.</param>
/// <param name="SourceLocation">Format-specific source location.</param>
public sealed record ParsedDocumentSection(
    string Content,
    int? PageNumber = null,
    string? SectionTitle = null,
    string? SourceLocation = null);
