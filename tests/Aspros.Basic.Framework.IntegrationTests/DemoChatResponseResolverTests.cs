using Rag.KnowledgeBase.Api;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoChatResponseResolverTests
{
    private static readonly DemoRetrievedChunk[] Sources =
    [
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "order-rules",
            "订单创建后初始状态为 Pending。支付成功后，订单状态变为 Paid。订单取消后，订单状态变为 Cancelled。",
            "chunk:1",
            0.9f),
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "operations",
            "当前 Demo 的 Worker 最大并发数为 2。",
            "chunk:2",
            0.8f)
    ];

    [Fact]
    public void Resolve_GeneratesCitationForEveryFactAndApiOwnedAbstention()
    {
        const string output = """
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Pending。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Pending。" }
                  ]
                },
                {
                  "type": "fact",
                  "text": "支付成功后，订单状态变为 Paid。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "支付成功后，订单状态变为 Paid。" }
                  ]
                },
                { "type": "abstention" }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(
            "订单创建后初始状态为 Pending。 [来源 1] 支付成功后，订单状态变为 Paid。 [来源 1] 现有资料未说明这一点，无法确定。",
            result.Answer);
        Assert.Equal([1], result.CitedSourceIndexes);
    }

    [Fact]
    public void Resolve_DropsFactualClaimsWithoutEvidence_AndUsesFixedAbstentionText()
    {
        const string output = """
            {
              "claims": [
                { "type": "fact", "text": "支付失败后订单变为 Failed。", "evidence": [] },
                { "type": "abstention", "text": "支付失败后订单变为 Failed，但资料未说明支付失败后的状态。" }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable.Answer, result.Answer);
        Assert.Empty(result.CitedSourceIndexes);
        Assert.DoesNotContain("Failed", result.Answer);
    }

    [Fact]
    public void Resolve_DropsEvidenceWhenQuoteDoesNotExistInSelectedSource()
    {
        const string output = """
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Failed。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Failed。" }
                  ]
                }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable, result);
    }

    [Fact]
    public void Resolve_DropsEvidenceWhenSourceIndexIsOutOfRange()
    {
        const string output = """
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Pending。",
                  "evidence": [
                    { "sourceIndex": 9, "quote": "订单创建后初始状态为 Pending。" }
                  ]
                }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable, result);
    }

    [Fact]
    public void Resolve_DoesNotAllowModelToInjectCitationMarkers()
    {
        const string output = """
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Pending。[来源 2]",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Pending。" }
                  ]
                }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal("订单创建后初始状态为 Pending。 [来源 1]", result.Answer);
        Assert.Equal([1], result.CitedSourceIndexes);
    }

    [Fact]
    public void Resolve_ReturnsSafeAbstentionForMalformedJson()
    {
        var result = DemoChatResponseResolver.Resolve("not json", Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable, result);
    }

    [Fact]
    public void Resolve_IgnoresUnknownClaimTypes()
    {
        const string output = """
            {
              "claims": [
                { "type": "maybe", "text": "支付失败后订单变为 Failed。", "evidence": [] }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable, result);
    }

    [Fact]
    public void Resolve_DeduplicatesAbstentionClaims()
    {
        const string output = """
            {
              "claims": [
                { "type": "abstention" },
                { "type": "abstention" }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable.Answer, result.Answer);
    }

    [Fact]
    public void ResolveWithDiagnostics_DistinguishesModelAbstentionFromRejectedFacts()
    {
        const string output = """
            {
              "claims": [
                { "type": "abstention" }
              ]
            }
            """;

        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);

        Assert.Equal(DemoResolvedChatResponse.Unanswerable, result.Response);
        Assert.True(result.Diagnostics.JsonParsed);
        Assert.Equal(1, result.Diagnostics.ClaimCount);
        Assert.Equal(0, result.Diagnostics.FactClaimCount);
        Assert.Equal(1, result.Diagnostics.AbstentionClaimCount);
        Assert.Equal(0, result.Diagnostics.AcceptedFactClaimCount);
        Assert.Equal(0, result.Diagnostics.RejectedInvalidEvidenceCount);
    }

    [Fact]
    public void ResolveWithDiagnostics_ReportsFactRejectedForInvalidEvidence()
    {
        const string output = """
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Failed。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Failed。" }
                  ]
                },
                { "type": "abstention" }
              ]
            }
            """;

        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);

        Assert.Equal(1, result.Diagnostics.FactClaimCount);
        Assert.Equal(1, result.Diagnostics.AbstentionClaimCount);
        Assert.Equal(0, result.Diagnostics.AcceptedFactClaimCount);
        Assert.Equal(1, result.Diagnostics.RejectedInvalidEvidenceCount);
    }

    [Fact]
    public void Resolve_ExtractsJsonAfterModelReasoningAndPreamble()
    {
        const string output = """
            <think>
            I should identify the supported order facts first.
            </think>
            Here is the requested structured response:
            ```json
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "订单创建后初始状态为 Pending。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Pending。" }
                  ]
                },
                { "type": "abstention" }
              ]
            }
            ```
            """;

        var result = DemoChatResponseResolver.ResolveWithDiagnostics(output, Sources);

        Assert.Equal(
            "订单创建后初始状态为 Pending。 [来源 1] 现有资料未说明这一点，无法确定。",
            result.Response.Answer);
        Assert.Equal([1], result.Response.CitedSourceIndexes);
        Assert.True(result.Diagnostics.JsonParsed);
        Assert.Equal(1, result.Diagnostics.AcceptedFactClaimCount);
    }

    [Fact]
    public void ChatPrompt_ExtractsSupportedFactsBeforeAbstaining()
    {
        Assert.Contains("只输出一个 JSON 对象", DemoChatPrompt.SystemPrompt);
        Assert.Contains("你的任务不是判断整个问题能否回答", DemoChatPrompt.SystemPrompt);
        Assert.Contains("只有在完全没有可回答事实时，才只输出 abstention", DemoChatPrompt.SystemPrompt);
        Assert.Contains("业务事件或状态变化之间的关系", DemoChatPrompt.SystemPrompt);
        Assert.Contains("同一个“状态”字段，不代表所有状态变化都与问题有关", DemoChatPrompt.SystemPrompt);
        Assert.Contains("Cancelled 状态属于另一条状态变化路径", DemoChatPrompt.SystemPrompt);
        Assert.Contains("正确输出", DemoChatPrompt.SystemPrompt);
        Assert.Contains("错误输出", DemoChatPrompt.SystemPrompt);
        Assert.DoesNotContain("事实句必须在句末标注", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void Resolve_AcceptsJsonInsideMarkdownCodeFence()
    {
        const string output = """
            ```json
            {
              "claims": [
                {
                  "type": "fact",
                  "text": "Worker 最大并发数为 2。",
                  "evidence": [
                    { "sourceIndex": 2, "quote": "当前 Demo 的 Worker 最大并发数为 2。" }
                  ]
                }
              ]
            }
            ```
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal("Worker 最大并发数为 2。 [来源 2]", result.Answer);
        Assert.Equal([2], result.CitedSourceIndexes);
    }
}
