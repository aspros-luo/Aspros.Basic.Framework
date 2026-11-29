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
        @"无法根据现有资料确定|无法从现有资料确定|资料未说明|资料没有说明|未提及.*(?:规定|要求|规则)|无法回答|资料不足",
        RegexOptions.CultureInvariant)]
    private static partial Regex InsufficientEvidencePattern();

    public static IReadOnlyList<int> Resolve(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (sourceCount <= 0)
        {
            return [];
        }

        var seen = new HashSet<int>();
        var citations = new List<int>();
        var segments = SentenceBoundaryPattern().Split(answer);
        foreach (var segment in segments)
        {
            var matches = CitationPattern().Matches(segment);
            if (matches.Count == 0 ||
                CitationOnlySegmentPattern().IsMatch(segment) ||
                InsufficientEvidencePattern().IsMatch(segment))
            {
                continue;
            }

            foreach (Match match in matches)
            {
                if (!int.TryParse(match.Groups[1].Value, out var index) ||
                    index < 1 || index > sourceCount || !seen.Add(index))
                {
                    continue;
                }

                citations.Add(index);
            }
        }

        return citations;
    }
}
