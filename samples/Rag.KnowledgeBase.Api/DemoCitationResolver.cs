using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Resolves model-emitted citation markers to the retrieval context supplied to the model.
/// This validates marker placement and reference range, not semantic entailment.
/// </summary>
public static partial class DemoCitationResolver
{
    [GeneratedRegex(@"\[来源\s*(\d+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationPattern();

    [GeneratedRegex(@"(?<=[。！？.!?])\s*|\r?\n+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceBoundaryPattern();

    [GeneratedRegex(@"^\s*(?:\[来源\s*\d+\]\s*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex CitationOnlySegmentPattern();

    [GeneratedRegex(
        @"无法根据现有资料确定|无法从现有资料确定|资料未说明|资料没有说明|未提及.*(?:规定|要求|规则)|无法回答|资料不足|均未涉及|均没有涉及|均未提及|均没有提及|未涉及与.{0,30}(?:相关|有关)|没有涉及与.{0,30}(?:相关|有关)|未提及与.{0,30}(?:相关|有关)|没有提及与.{0,30}(?:相关|有关)",
        RegexOptions.CultureInvariant)]
    private static partial Regex InsufficientEvidencePattern();

    [GeneratedRegex(@"(?m)^[ \t]*\r?\n", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyLinePattern();

    [GeneratedRegex(@"\s+([。！？.!?])", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceBeforePunctuationPattern();

    public static IReadOnlyList<int> Resolve(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return GetValidCitationMatches(answer, sourceCount)
            .Select(match => match.Index)
            .ToArray();
    }

    /// <summary>
    /// Removes citation markers that are detached from a factual statement,
    /// attached to an insufficient-evidence statement, duplicated, or out of range.
    /// </summary>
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

    private static IReadOnlyList<CitationMatch> GetValidCitationMatches(
        string answer,
        int sourceCount)
    {
        if (sourceCount <= 0)
        {
            return [];
        }

        var seen = new HashSet<int>();
        var citations = new List<CitationMatch>();
        var segmentStart = 0;

        foreach (Match boundary in SentenceBoundaryPattern().Matches(answer))
        {
            AddSegment(answer, segmentStart, boundary.Index, sourceCount, seen, citations);
            segmentStart = boundary.Index + boundary.Length;
        }

        AddSegment(answer, segmentStart, answer.Length, sourceCount, seen, citations);
        return citations;
    }

    private static void AddSegment(
        string answer,
        int start,
        int end,
        int sourceCount,
        HashSet<int> seen,
        List<CitationMatch> citations)
    {
        if (end <= start)
        {
            return;
        }

        var segment = answer[start..end];
        if (CitationOnlySegmentPattern().IsMatch(segment) ||
            InsufficientEvidencePattern().IsMatch(segment))
        {
            return;
        }

        foreach (Match match in CitationPattern().Matches(segment))
        {
            if (!int.TryParse(match.Groups[1].Value, out var index) ||
                index < 1 || index > sourceCount || !seen.Add(index))
            {
                continue;
            }

            citations.Add(new CitationMatch(index, start + match.Index, match.Length));
        }
    }

    private readonly record struct CitationMatch(int Index, int Start, int Length);
}
