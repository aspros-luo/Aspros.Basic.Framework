using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Converts structured model claims into an answer with API-generated citations.
/// Evidence quotes must be present in the referenced retrieved chunk. This proves
/// traceability to source text, not semantic entailment.
/// </summary>
public static partial class DemoChatResponseResolver
{
    private const string AbstentionText = "当前检索到的资料不足以回答这个问题。";
    private const string PartialAbstentionText = "现有资料未说明这一点，无法确定。";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [GeneratedRegex(@"\[来源\s*\d+\]", RegexOptions.CultureInvariant)]
    private static partial Regex ModelCitationPattern();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespacePattern();

    public static DemoResolvedChatResponse Resolve(
        string modelOutput,
        IReadOnlyList<DemoRetrievedChunk> sources)
    {
        ArgumentNullException.ThrowIfNull(modelOutput);
        ArgumentNullException.ThrowIfNull(sources);

        ChatModelResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<ChatModelResponse>(
                StripJsonCodeFence(modelOutput), JsonOptions);
        }
        catch (JsonException)
        {
            return DemoResolvedChatResponse.Unanswerable;
        }

        if (response?.Claims is null || response.Claims.Count == 0)
        {
            return DemoResolvedChatResponse.Unanswerable;
        }

        var answerClaims = new List<string>();
        var citedIndexes = new HashSet<int>();
        var hasAbstention = false;

        foreach (var claim in response.Claims)
        {
            switch (claim.Type?.Trim().ToLowerInvariant())
            {
                case "abstention":
                    // Never trust model-authored abstention text: it could contain
                    // unsupported facts alongside a refusal phrase.
                    hasAbstention = true;
                    break;

                case "fact":
                    var text = NormalizeClaimText(claim.Text);
                    if (text.Length == 0 || claim.Evidence is not { Count: > 0 })
                    {
                        continue;
                    }

                    var validIndexes = claim.Evidence
                        .Where(item => IsValidEvidence(item, sources))
                        .Select(item => item.SourceIndex)
                        .Distinct()
                        .Order()
                        .ToArray();

                    // A factual claim is accepted only when at least one quoted
                    // fragment exists in the exact source it references.
                    if (validIndexes.Length == 0)
                    {
                        continue;
                    }

                    answerClaims.Add(
                        $"{text} {string.Join(" ", validIndexes.Select(index => $"[来源 {index}]"))}");
                    foreach (var index in validIndexes)
                    {
                        citedIndexes.Add(index);
                    }
                    break;
            }
        }

        if (hasAbstention)
        {
            // A partial answer must not claim that the entire question is unanswerable.
            answerClaims.Add(answerClaims.Count > 0 ? PartialAbstentionText : AbstentionText);
        }

        if (answerClaims.Count == 0)
        {
            return DemoResolvedChatResponse.Unanswerable;
        }

        return new DemoResolvedChatResponse(
            string.Join(" ", answerClaims),
            citedIndexes.Order().ToArray());
    }

    private static bool IsValidEvidence(
        ChatModelEvidence evidence,
        IReadOnlyList<DemoRetrievedChunk> sources)
    {
        if (evidence.SourceIndex < 1 ||
            evidence.SourceIndex > sources.Count ||
            string.IsNullOrWhiteSpace(evidence.Quote))
        {
            return false;
        }

        var source = NormalizeWhitespace(sources[evidence.SourceIndex - 1].Content);
        var quote = NormalizeWhitespace(evidence.Quote);
        return quote.Length >= 8 && source.Contains(quote, StringComparison.Ordinal);
    }

    private static string NormalizeClaimText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = ModelCitationPattern().Replace(value.Trim(), string.Empty).Trim();
        return text.Length == 0 ? string.Empty : text;
    }

    private static string NormalizeWhitespace(string value) =>
        WhitespacePattern().Replace(value, " ").Trim();

    private static string StripJsonCodeFence(string value)
    {
        var trimmed = value.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstLineEnd = trimmed.IndexOf('\n');
        var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        return firstLineEnd >= 0 && lastFence > firstLineEnd
            ? trimmed[(firstLineEnd + 1)..lastFence].Trim()
            : trimmed;
    }

    internal sealed class ChatModelResponse
    {
        public ChatModelResponse() { }
        public List<ChatModelClaim>? Claims { get; init; }
    }

    internal sealed class ChatModelClaim
    {
        public ChatModelClaim() { }
        public string? Type { get; init; }
        public string? Text { get; init; }
        public List<ChatModelEvidence>? Evidence { get; init; }
    }

    internal sealed class ChatModelEvidence
    {
        public ChatModelEvidence() { }
        public int SourceIndex { get; init; }
        public string? Quote { get; init; }
    }
}

public sealed record DemoResolvedChatResponse(
    string Answer,
    IReadOnlyList<int> CitedSourceIndexes)
{
    public static DemoResolvedChatResponse Unanswerable { get; } =
        new("当前检索到的资料不足以回答这个问题。", []);
}
