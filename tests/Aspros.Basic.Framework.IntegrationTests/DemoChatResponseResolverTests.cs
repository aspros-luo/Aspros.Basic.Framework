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
    public void Resolve_GeneratesCitationForEveryClaimFromVerifiedQuotedEvidence()
    {
        const string output = """
            {
              "claims": [
                {
                  "text": "订单创建后初始状态为 Pending。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "订单创建后初始状态为 Pending。" }
                  ]
                },
                {
                  "text": "支付成功后，订单状态变为 Paid。",
                  "evidence": [
                    { "sourceIndex": 1, "quote": "支付成功后，订单状态变为 Paid。" }
                  ]
                },
                {
                  "text": "当前检索到的资料未说明支付失败后的状态，因此无法确定。",
                  "evidence": []
                }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal(
            "订单创建后初始状态为 Pending。 [来源 1] 支付成功后，订单状态变为 Paid。 [来源 1] 当前检索到的资料未说明支付失败后的状态，因此无法确定。",
            result.Answer);
        Assert.Equal([1], result.CitedSourceIndexes);
    }

    [Fact]
    public void Resolve_DropsFactualClaimsWithoutEvidence()
    {
        const string output = """
            {
              "claims": [
                { "text": "支付失败后订单变为 Failed。", "evidence": [] },
                { "text": "当前资料未说明支付失败后的状态。", "evidence": [] }
              ]
            }
            """;

        var result = DemoChatResponseResolver.Resolve(output, Sources);

        Assert.Equal("当前资料未说明支付失败后的状态。", result.Answer);
        Assert.Empty(result.CitedSourceIndexes);
    }

    [Fact]
    public void Resolve_DropsEvidenceWhenQuoteDoesNotExistInSelectedSource()
    {
        const string output = """
            {
              "claims": [
                {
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
    public void ChatPrompt_RequiresQuotedEvidenceAndJsonClaims()
    {
        Assert.Contains("最终只能输出一个 JSON 对象", DemoChatPrompt.SystemPrompt);
        Assert.Contains("逐字复制的连续原文", DemoChatPrompt.SystemPrompt);
        Assert.Contains("每个事实句都必须提供至少一条直接支持它的 evidence", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void Resolve_AcceptsJsonInsideMarkdownCodeFence()
    {
        const string output = """
            ```json
            {
              "claims": [
                {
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
