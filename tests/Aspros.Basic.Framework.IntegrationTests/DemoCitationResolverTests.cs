using Rag.KnowledgeBase.Api;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoCitationResolverTests
{
    [Fact]
    public void Resolve_ReturnsOnlyDistinctValidCitationIndexesInAnswerOrder()
    {
        var result = DemoCitationResolver.Resolve(
            "订单由商品服务提供库存 [来源 2]，并且价格也由商品服务提供 [来源 1] [来源 2] [来源 9]。",
            sourceCount: 3);

        Assert.Equal([2, 1], result);
    }

    [Fact]
    public void Resolve_ReturnsEmptyWhenAnswerContainsNoCitation()
    {
        Assert.Empty(DemoCitationResolver.Resolve(
            "知识库中没有足够资料，暂时无法回答。",
            sourceCount: 3));
    }

    [Fact]
    public void Resolve_ReturnsEmptyWhenThereAreNoSources()
    {
        Assert.Empty(DemoCitationResolver.Resolve("事实 [来源 1]", sourceCount: 0));
    }

    [Fact]
    public void Resolve_IgnoresMalformedAndOutOfRangeMarkers()
    {
        var result = DemoCitationResolver.Resolve(
            "[来源 0] [来源 x] [来源 4] [来源 1]",
            sourceCount: 2);

        Assert.Equal([1], result);
    }

    [Fact]
    public void Resolve_IgnoresDetachedCitationOnlyLines()
    {
        var result = DemoCitationResolver.Resolve(
            "无法根据现有资料确定审计周期。\n\n[来源 1]\n[来源 2]",
            sourceCount: 2);

        Assert.Empty(result);
    }

    [Fact]
    public void Resolve_IgnoresCitationsAttachedToInsufficientEvidenceStatements()
    {
        var result = DemoCitationResolver.Resolve(
            "资料未说明支付失败后的状态，无法根据现有资料确定 [来源 1]。",
            sourceCount: 1);

        Assert.Empty(result);
    }

    [Fact]
    public void Resolve_IgnoresCitationsOnStatementsThatSaySourcesDoNotCoverTheTopic()
    {
        var result = DemoCitationResolver.Resolve(
            "来源 1、来源 2 和来源 3 均未涉及与企业财务报表审计周期相关的内容 [来源 1] [来源 2] [来源 3]。",
            sourceCount: 3);

        Assert.Empty(result);
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_RemovesCitationsFromIrrelevantSourceExplanations()
    {
        var result = DemoCitationResolver.RemoveInvalidCitationMarkers(
            "来源 1、来源 2 和来源 3 均未涉及与企业财务报表审计周期相关的内容 [来源 1] [来源 2] [来源 3]。",
            sourceCount: 3);

        Assert.Equal("来源 1、来源 2 和来源 3 均未涉及与企业财务报表审计周期相关的内容。", result);
    }

    [Fact]
    public void Resolve_KeepsCitationsAttachedToSupportedStatementsInMixedAnswers()
    {
        var result = DemoCitationResolver.Resolve(
            "订单创建后初始状态为 Pending [来源 1]。支付失败后的状态无法确定。",
            sourceCount: 1);

        Assert.Equal([1], result);
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_RemovesDetachedCitationLines()
    {
        var result = DemoCitationResolver.RemoveInvalidCitationMarkers(
            "无法根据现有资料确定审计周期。\n\n[来源 1]\n[来源 2]",
            sourceCount: 2);

        Assert.Equal("无法根据现有资料确定审计周期。", result);
        Assert.Empty(DemoCitationResolver.Resolve(result, sourceCount: 2));
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_RemovesCitationFromInsufficientEvidenceSentence()
    {
        var result = DemoCitationResolver.RemoveInvalidCitationMarkers(
            "资料未说明支付失败后的状态，无法根据现有资料确定 [来源 1]。",
            sourceCount: 1);

        Assert.Equal("资料未说明支付失败后的状态，无法根据现有资料确定。", result);
        Assert.Empty(DemoCitationResolver.Resolve(result, sourceCount: 1));
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_PreservesCitationForSupportedFact()
    {
        var result = DemoCitationResolver.RemoveInvalidCitationMarkers(
            "订单创建后初始状态为 Pending [来源 1]。支付失败后的状态无法确定。",
            sourceCount: 1);

        Assert.Equal("订单创建后初始状态为 Pending [来源 1]。支付失败后的状态无法确定。", result);
        Assert.Equal([1], DemoCitationResolver.Resolve(result, sourceCount: 1));
    }

    [Fact]
    public void ChatPrompt_RequiresDirectEvidenceForCitations()
    {
        Assert.Contains("只能引用直接支持该陈述的来源", DemoChatPrompt.SystemPrompt);
        Assert.Contains("主题相关、包含相似词或讨论相邻概念，不构成证据", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void ChatPrompt_ForbidsCitationsForAnswersThatOnlyStateInsufficientEvidence()
    {
        Assert.Contains("不得为了让拒答看起来有依据而引用来源", DemoChatPrompt.SystemPrompt);
        Assert.Contains("拒答文本由 API 生成", DemoChatPrompt.SystemPrompt);
        Assert.Contains("""{"claims":[{"type":"abstention"}]}""", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void ChatPrompt_RequiresCitationForEverySupportedFactAndSeparatesUnsupportedClaims()
    {
        Assert.Contains("该事实所在的句子就必须在句末标注直接支持它的引用", DemoChatPrompt.SystemPrompt);
        Assert.Contains("必须将二者拆成不同声明", DemoChatPrompt.SystemPrompt);
        Assert.Contains("未说明部分使用 abstention 类型", DemoChatPrompt.SystemPrompt);
        Assert.Contains("如果某个事实无法找到直接支持它的来源，就不要陈述该事实", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void ChatPrompt_ForbidsListingIrrelevantSourcesAsEvidence()
    {
        Assert.Contains("不要逐一列举或评价检索来源是否涉及该主题", DemoChatPrompt.SystemPrompt);
        Assert.Contains("不要写带引用的来源评价", DemoChatPrompt.SystemPrompt);
    }

    [Fact]
    public void ChatPrompt_DistinguishesMissingEvidenceFromGlobalAbsence()
    {
        Assert.Contains("不要把检索范围内没有找到规则扩大表述为整个系统或组织绝对不存在该规则",
            DemoChatPrompt.SystemPrompt);
        Assert.Contains("该事实所在的句子就必须在句末标注直接支持它的引用",
            DemoChatPrompt.SystemPrompt);
        Assert.Contains("必须将二者拆成不同声明", DemoChatPrompt.SystemPrompt);
    }
}
