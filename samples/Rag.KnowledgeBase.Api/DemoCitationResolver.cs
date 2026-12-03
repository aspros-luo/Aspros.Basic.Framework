using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Parses the Demo [来源 N] syntax and maps markers to this request's retrieved sources.
/// A marker may follow its supporting text inline or on the next line in the same paragraph.
/// A marker in a separate paragraph is treated as detached. This is traceability validation,
/// not semantic entailment validation.
/// </summary>
public static partial class DemoCitationResolver
{
    [GeneratedRegex(@"\[来源\s*([^\]]*)\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationPattern();

    [GeneratedRegex(@"(?m)(?:\r?\n)[ \t]*(?:\r?\n)", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphBoundaryPattern();

    [GeneratedRegex(@"(?m)^[ \t]*\r?\n", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyLinePattern();

    [GeneratedRegex(@"\s+([。！？.!?])", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceBeforePunctuationPattern();

    public static IReadOnlyList<int> Resolve(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return GetValidCitationMatches(answer, sourceCount)
            .Select(match => match.Index)
            .Distinct()
            .ToArray();
    }

    public static string RemoveInvalidCitationMarkers(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var validStarts = GetValidCitationMatches(answer, sourceCount)
            .Select(match => match.Start)
            .ToHashSet();

        var sanitized = CitationPattern().Replace(answer, match =>
            validStarts.Contains(match.Index) ? match.Value : string.Empty);
        sanitized = EmptyLinePattern().Replace(sanitized, string.Empty);
        sanitized = WhitespaceBeforePunctuationPattern().Replace(sanitized, "$1");
        return sanitized.TrimEnd();
    }

    private static IReadOnlyList<CitationMatch> GetValidCitationMatches(string answer, int sourceCount)
    {
        if (sourceCount <= 0)
        {
            return [];
        }

        var paragraphStart = 0;
        var paragraphBoundaries = ParagraphBoundaryPattern().Matches(answer);
        var boundaryIndex = 0;
        var citations = new List<CitationMatch>();

        foreach (Match marker in CitationPattern().Matches(answer))
        {
            while (boundaryIndex < paragraphBoundaries.Count &&
                   paragraphBoundaries[boundaryIndex].Index + paragraphBoundaries[boundaryIndex].Length <= marker.Index)
            {
                paragraphStart = paragraphBoundaries[boundaryIndex].Index +
                                 paragraphBoundaries[boundaryIndex].Length;
                boundaryIndex++;
            }

            if (!int.TryParse(marker.Groups[1].Value.Trim(), out var index) ||
                index < 1 ||
                index > sourceCount)
            {
                continue;
            }

            var paragraphPrefix = answer[paragraphStart..marker.Index];
            if (!HasSupportingTextBeforeMarker(paragraphPrefix))
            {
                continue;
            }

            citations.Add(new CitationMatch(index, marker.Index));
        }

        return citations;
    }

    private static bool HasSupportingTextBeforeMarker(string paragraphPrefix)
    {
        var text = CitationPattern().Replace(paragraphPrefix, string.Empty).TrimEnd();
        if (text.Length == 0)
        {
            return false;
        }

        ReadOnlySpan<char> sentenceTerminators = ['。', '！', '？', '.', '!', '?'];
        var lastTerminator = text.LastIndexOfAny(sentenceTerminators);
        if (lastTerminator < 0 || !string.IsNullOrWhiteSpace(text[(lastTerminator + 1)..]))
        {
            return true;
        }

        // A marker immediately after sentence punctuation (including on the next line)
        // belongs to the preceding sentence. Do not let earlier unrelated sentences
        // make a citation-only paragraph appear attached.
        var precedingText = text[..lastTerminator];
        var previousTerminator = precedingText.LastIndexOfAny(sentenceTerminators);
        return !string.IsNullOrWhiteSpace(precedingText[(previousTerminator + 1)..]);
    }

    private readonly record struct CitationMatch(int Index, int Start);
}
