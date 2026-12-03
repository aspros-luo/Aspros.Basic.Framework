using System.Text.RegularExpressions;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Preserves the model answer and validates citation syntax/source-index mapping only.
/// It does not prove semantic entailment.
/// </summary>
public static partial class DemoChatResponseResolver
{
    [GeneratedRegex(@"\[来源[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex CitationMarkerPattern();

    public static DemoChatResolutionResult ResolveWithDiagnostics(
        string modelOutput,
        IReadOnlyList<DemoRetrievedChunk> sources)
    {
        ArgumentNullException.ThrowIfNull(modelOutput);
        ArgumentNullException.ThrowIfNull(sources);

        var originalMarkerCount = CitationMarkerPattern().Matches(modelOutput).Count;
        var answer = DemoCitationResolver.RemoveInvalidCitationMarkers(modelOutput, sources.Count);
        var citations = DemoCitationResolver.Resolve(answer, sources.Count);
        var remainingMarkerCount = CitationMarkerPattern().Matches(answer).Count;
        var rejectedMarkerCount = Math.Max(0, originalMarkerCount - remainingMarkerCount);

        var status = originalMarkerCount == 0
            ? DemoCitationValidationStatus.NotPresent
            : rejectedMarkerCount == 0
                ? DemoCitationValidationStatus.SyntacticallyValid
                : DemoCitationValidationStatus.SyntacticallyValidWithWarnings;

        return new(
            new DemoResolvedChatResponse(answer, citations),
            new DemoChatResolutionDiagnostics(status, originalMarkerCount, remainingMarkerCount, rejectedMarkerCount));
    }
}

public enum DemoCitationValidationStatus
{
    NotApplicable,
    NotPresent,
    SyntacticallyValid,
    SyntacticallyValidWithWarnings
}

public sealed record DemoResolvedChatResponse(string Answer, IReadOnlyList<int> CitedSourceIndexes);

public sealed record DemoChatResolutionDiagnostics(
    DemoCitationValidationStatus CitationStatus,
    int CitationMarkerCount,
    int ValidCitationMarkerCount,
    int RejectedCitationMarkerCount);

public sealed record DemoChatResolutionResult(
    DemoResolvedChatResponse Response,
    DemoChatResolutionDiagnostics Diagnostics);
