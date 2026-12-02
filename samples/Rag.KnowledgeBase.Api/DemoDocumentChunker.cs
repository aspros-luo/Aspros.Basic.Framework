using Aspros.Base.Framework.RAG.Abstractions;

namespace Rag.KnowledgeBase.Api;

public sealed record DemoDocumentChunk(string Content, int? PageNumber, string? SectionTitle, string? SourceLocation);

public static class DemoDocumentChunker
{
    private const int MaxChunkCharacters = 1200;

    public static IReadOnlyList<DemoDocumentChunk> Create(ParsedDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var chunks = new List<DemoDocumentChunk>();
        foreach (var section in document.Sections)
        {
            if (string.IsNullOrWhiteSpace(section.Content)) continue;
            var current = new System.Text.StringBuilder();
            foreach (var rawParagraph in section.Content.Replace("\r\n", "\n", StringComparison.Ordinal)
                         .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                for (var offset = 0; offset < rawParagraph.Length; offset += MaxChunkCharacters)
                {
                    var part = rawParagraph.Substring(offset, Math.Min(MaxChunkCharacters, rawParagraph.Length - offset));
                    if (current.Length > 0 && current.Length + Environment.NewLine.Length + part.Length > MaxChunkCharacters)
                        Flush();
                    if (current.Length > 0) current.AppendLine();
                    current.Append(part);
                }
            }
            Flush();

            void Flush()
            {
                var value = current.ToString().Trim();
                if (value.Length > 0)
                    chunks.Add(new DemoDocumentChunk(value, section.PageNumber, section.SectionTitle, section.SourceLocation));
                current.Clear();
            }
        }
        return chunks;
    }
}
