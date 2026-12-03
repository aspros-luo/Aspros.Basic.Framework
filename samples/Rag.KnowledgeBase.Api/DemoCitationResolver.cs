using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Parses the Demo [来源 N] syntax and maps markers to this request's retrieved sources.
/// This is traceability validation, not semantic entailment validation.
/// </summary>
public static partial class DemoCitationResolver
{
    [GeneratedRegex(@"\[来源\s*([^\]]*)\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationPattern();

    [GeneratedRegex(@"(?<=[。！？.!?])\s*|\r?\n+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceBoundaryPattern();

    [GeneratedRegex(@"^\s*(?:\[来源[^\]]*\]\s*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex CitationOnlySegmentPattern();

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

        var citations = new List<CitationMatch>();
        var segmentStart = 0;
        foreach (Match boundary in SentenceBoundaryPattern().Matches(answer))
        {
            AddSegment(answer, segmentStart, boundary.Index, sourceCount, citations);
            segmentStart = boundary.Index + boundary.Length;
        }

        AddSegment(answer, segmentStart, answer.Length, sourceCount, citations);
        return citations;
    }

    private static void AddSegment(
        string answer,
        int start,
        int end,
        int sourceCount,
        List<CitationMatch> citations)
    {
        if (end <= start)
        {
            return;
        }

        var segment = answer[start..end];
        if (CitationOnlySegmentPattern().IsMatch(segment))
        {
            return;
        }

        foreach (Match match in CitationPattern().Matches(segment))
        {
            if (!int.TryParse(match.Groups[1].Value.Trim(), out var index) ||
                index < 1 || index > sourceCount)
            {
                continue;
            }

            citations.Add(new CitationMatch(index, start + match.Index));
        }
    }

    private readonly record struct CitationMatch(int Index, int Start);
}
