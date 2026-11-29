using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Resolves model-emitted citation markers to the retrieval context supplied to the model.
/// This validates citation references, not the factual entailment of the cited content.
/// </summary>
public static partial class DemoCitationResolver
{
    [GeneratedRegex(@"\[来源\s*(\d+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationPattern();

    public static IReadOnlyList<int> Resolve(string answer, int sourceCount)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (sourceCount <= 0)
        {
            return [];
        }

        var seen = new HashSet<int>();
        var citations = new List<int>();
        foreach (Match match in CitationPattern().Matches(answer))
        {
            if (!int.TryParse(match.Groups[1].Value, out var index) ||
                index < 1 || index > sourceCount || !seen.Add(index))
            {
                continue;
            }

            citations.Add(index);
        }

        return citations;
    }
}
