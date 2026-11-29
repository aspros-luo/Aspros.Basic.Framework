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
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [GeneratedRegex(@"\[来源\s*\d+\]", RegexOptions.CultureInvariant)]
    private static partial Regex ModelCitationPattern();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespacePattern();

    [GeneratedRegex(
        @"无法根据现有资料确定|无法从现有资料确定|资料未说明|资料没有说明|无法回答|资料不足|当前检索到的资料未说明",
        RegexOptions.CultureInvariant)]
    private static partial Regex InsufficientEvidencePattern();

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

        foreach (var claim in response.Claims)
        {
            var text = NormalizeClaimText(claim.Text);
            if (text.Length == 0)
            {
                continue;
            }

            var evidence = claim.Evidence ?? [];
            if (evidence.Count == 0)
            {
                // Uncited model text is accepted only when it explicitly abstains.
                if (InsufficientEvidencePattern().IsMatch(text))
                {
                    answerClaims.Add(text);
                }

                continue;
            }

            var validIndexes = evidence
                .Where(item => IsValidEvidence(item, sources))
                .Select(item => item.SourceIndex)
                .Distinct()
                .Order()
                .ToArray();

            // Do not return a factual claim when all of its supplied evidence is invalid.
            if (validIndexes.Length == 0)
            {
                continue;
            }

            answerClaims.Add($"{text} {string.Join(" ", validIndexes.Select(index => $"[来源 {index}]"))}");
            foreach (var index in validIndexes)
            {
                citedIndexes.Add(index);
            }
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
