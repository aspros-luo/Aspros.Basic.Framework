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
        IReadOnlyList<DemoRetrievedChunk> sources) =>
        ResolveWithDiagnostics(modelOutput, sources).Response;

    /// <summary>
    /// Resolves model claims and returns aggregate diagnostics without retaining or
    /// logging model-authored text, evidence quotes, or retrieved document content.
    /// </summary>
    public static DemoChatResolutionResult ResolveWithDiagnostics(
        string modelOutput,
        IReadOnlyList<DemoRetrievedChunk> sources)
    {
        ArgumentNullException.ThrowIfNull(modelOutput);
        ArgumentNullException.ThrowIfNull(sources);

        ChatModelResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<ChatModelResponse>(
                ExtractJsonPayload(modelOutput), JsonOptions);
        }
        catch (JsonException)
        {
            return new(
                DemoResolvedChatResponse.Unanswerable,
                new(false, 0, 0, 0, 0, 0, 0, 0));
        }

        if (response?.Claims is null || response.Claims.Count == 0)
        {
            return new(
                DemoResolvedChatResponse.Unanswerable,
                new(true, response?.Claims?.Count ?? 0, 0, 0, 0, 0, 0, 0));
        }

        var answerClaims = new List<string>();
        var citedIndexes = new HashSet<int>();
        var hasAbstention = false;
        var factClaims = 0;
        var abstentionClaims = 0;
        var acceptedFactClaims = 0;
        var rejectedMissingText = 0;
        var rejectedMissingEvidence = 0;
        var rejectedInvalidEvidence = 0;

        foreach (var claim in response.Claims)
        {
            switch (claim.Type?.Trim().ToLowerInvariant())
            {
                case "abstention":
                    hasAbstention = true;
                    abstentionClaims++;
                    break;

                case "fact":
                    factClaims++;
                    var text = NormalizeClaimText(claim.Text);
                    if (text.Length == 0)
                    {
                        rejectedMissingText++;
                        continue;
                    }

                    if (claim.Evidence is not { Count: > 0 })
                    {
                        rejectedMissingEvidence++;
                        continue;
                    }

                    var validIndexes = claim.Evidence
                        .Where(item => IsValidEvidence(item, sources))
                        .Select(item => item.SourceIndex)
                        .Distinct()
                        .Order()
                        .ToArray();

                    if (validIndexes.Length == 0)
                    {
                        rejectedInvalidEvidence++;
                        continue;
                    }

                    answerClaims.Add(
                        $"{text} {string.Join(" ", validIndexes.Select(index => $"[来源 {index}]"))}");
                    acceptedFactClaims++;
                    foreach (var index in validIndexes)
                    {
                        citedIndexes.Add(index);
                    }
                    break;
            }
        }

        if (hasAbstention)
        {
            answerClaims.Add(answerClaims.Count > 0 ? PartialAbstentionText : AbstentionText);
        }

        var resolved = answerClaims.Count == 0
            ? DemoResolvedChatResponse.Unanswerable
            : new DemoResolvedChatResponse(
                string.Join(" ", answerClaims),
                citedIndexes.Order().ToArray());

        return new(
            resolved,
            new(
                true,
                response.Claims.Count,
                factClaims,
                abstentionClaims,
                acceptedFactClaims,
                rejectedMissingText,
                rejectedMissingEvidence,
                rejectedInvalidEvidence));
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

    private static string ExtractJsonPayload(string value)
    {
        var trimmed = Regex.Replace(
            value.Trim(),
            @"<think\\b[^>]*>[\\s\\S]*?</think\\s*>",
            string.Empty,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();

        const string fence = "```";
        if (trimmed.StartsWith(fence, StringComparison.Ordinal))
        {
            var firstLineEnd = trimmed.IndexOf('\\n');
            var lastFence = trimmed.LastIndexOf(fence, StringComparison.Ordinal);
            if (firstLineEnd >= 0 && lastFence > firstLineEnd)
            {
                trimmed = trimmed[(firstLineEnd + 1)..lastFence].Trim();
            }
        }

        var jsonStart = trimmed.IndexOf('{');
        if (jsonStart < 0)
        {
            return trimmed;
        }

        var depth = 0;
        var inString = false;
        var escaped = false;
        for (var index = jsonStart; index < trimmed.Length; index++)
        {
            var character = trimmed[index];
            if (inString)
            {
                if (escaped) escaped = false;
                else if (character == '\\\\') escaped = true;
                else if (character == '"') inString = false;
                continue;
            }

            if (character == '"') inString = true;
            else if (character == '{') depth++;
            else if (character == '}' && --depth == 0)
                return trimmed[jsonStart..(index + 1)];
        }

        return trimmed[jsonStart..];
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

public sealed record DemoChatResolutionDiagnostics(
    bool JsonParsed,
    int ClaimCount,
    int FactClaimCount,
    int AbstentionClaimCount,
    int AcceptedFactClaimCount,
    int RejectedMissingTextCount,
    int RejectedMissingEvidenceCount,
    int RejectedInvalidEvidenceCount);

public sealed record DemoChatResolutionResult(
    DemoResolvedChatResponse Response,
    DemoChatResolutionDiagnostics Diagnostics);
