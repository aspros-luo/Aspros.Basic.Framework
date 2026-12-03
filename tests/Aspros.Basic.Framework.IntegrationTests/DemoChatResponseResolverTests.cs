using Rag.KnowledgeBase.Api;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoChatResponseResolverTests
{
    private static readonly DemoRetrievedChunk[] Sources =
    [
        new(Guid.NewGuid(), Guid.NewGuid(), "order-rules",
            "订单创建后初始状态为 Pending。支付成功后，订单状态变为 Paid。订单取消后，订单状态变为 Cancelled。",
            "chunk:1", 0.9f),
        new(Guid.NewGuid(), Guid.NewGuid(), "operations",
            "当前 Demo 的 Worker 最大并发数为 2.", "chunk:2", 0.8f)
    ];

    [Fact]
    public void Resolve_PreservesOrdinaryTextWithoutRequiringStructuredJson()
    {
        const string output = "订单创建后初始状态为 Pending。";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Empty(result.Response.CitedSourceIndexes);
        Assert.Equal(DemoCitationValidationStatus.NotPresent, result.Diagnostics.CitationStatus);
    }

    [Fact]
    public void Resolve_MapsValidCitationMarkersToCurrentRequestSources()
    {
        const string output = "订单创建后初始状态为 Pending [来源 1]。Worker 并发数为 2 [来源 2]。";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Equal([1, 2], result.Response.CitedSourceIndexes);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValid, result.Diagnostics.CitationStatus);
        Assert.Equal(0, result.Diagnostics.RejectedCitationMarkerCount);
    }

    [Fact]
    public void Resolve_RemovesOutOfRangeAndMalformedCitationMarkersButKeepsAnswer()
    {
        const string output = "可读答案 [来源 9]，仍然保留 [来源 x]。";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal("可读答案 ，仍然保留。", result.Response.Answer);
        Assert.Empty(result.Response.CitedSourceIndexes);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValidWithWarnings, result.Diagnostics.CitationStatus);
        Assert.Equal(2, result.Diagnostics.RejectedCitationMarkerCount);
    }

    [Theory]
    [InlineData("Qdrant stores vector representations and identifiers for semantic retrieval. [来源 1]")]
    [InlineData("Qdrant stores vector representations and identifiers for semantic retrieval.\\n[来源 1]")]
    [InlineData("Qdrant stores vector representations and identifiers for semantic retrieval\\n[来源 1]")]
    public void Resolve_AcceptsCitationAfterSentencePunctuationOrOnFollowingLine(string output)
    {
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Equal([1], result.Response.CitedSourceIndexes);
        Assert.Equal(1, result.Diagnostics.CitationMarkerCount);
        Assert.Equal(1, result.Diagnostics.ValidCitationMarkerCount);
        Assert.Equal(0, result.Diagnostics.RejectedCitationMarkerCount);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValid, result.Diagnostics.CitationStatus);
    }

    [Fact]
    public void Resolve_RejectsCitationInSeparateParagraphWithoutDeletingTheAnswer()
    {
        const string output = "Qdrant stores vector representations.\\n\\n[来源 1]";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal("Qdrant stores vector representations.", result.Response.Answer);
        Assert.Empty(result.Response.CitedSourceIndexes);
        Assert.Equal(1, result.Diagnostics.CitationMarkerCount);
        Assert.Equal(0, result.Diagnostics.ValidCitationMarkerCount);
        Assert.Equal(1, result.Diagnostics.RejectedCitationMarkerCount);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValidWithWarnings, result.Diagnostics.CitationStatus);
    }

    [Fact]
    public void Resolve_AllowsTheSameSourceToBeCitedByMultipleStatements()
    {
        const string output = "订单初始状态为 Pending [来源 1]。支付成功后状态为 Paid [来源 1]。";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Equal([1], result.Response.CitedSourceIndexes);
        Assert.Equal(2, result.Diagnostics.ValidCitationMarkerCount);
    }

    [Fact]
    public void Resolve_DoesNotUseLanguageHeuristicsToJudgeCitationMeaning()
    {
        const string output = "资料没有说明支付失败后的状态 [来源 1]。";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Equal([1], result.Response.CitedSourceIndexes);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValid, result.Diagnostics.CitationStatus);
    }

    [Fact]
    public void Resolve_PreservesCustomJsonOutputWithoutInterpretingItsSchema()
    {
        const string output = """{"answer":"ready","confidence":"low","customField":42}""";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
        Assert.Empty(result.Response.CitedSourceIndexes);
    }

    [Fact]
    public void Resolve_RemovesCitationMarkersWhenThereAreNoSources()
    {
        var result = DemoChatResponseResolver.ResolveWithDiagnostics("回答 [来源 1]", []);
        Assert.Equal("回答", result.Response.Answer);
        Assert.Empty(result.Response.CitedSourceIndexes);
        Assert.Equal(DemoCitationValidationStatus.SyntacticallyValidWithWarnings, result.Diagnostics.CitationStatus);
    }

    [Fact]
    public void Resolve_DoesNotReplaceMalformedModelOutputWithAFrameworkAnswer()
    {
        const string output = "This is not JSON, but it is still the model's response.";
        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);
        Assert.Equal(output, result.Response.Answer);
    }
}
