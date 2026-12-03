using Rag.KnowledgeBase.Api;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoCitationResolverTests
{
    [Fact]
    public void Resolve_ReturnsDistinctValidSourceIndexesInFirstOccurrenceOrder()
    {
        var result = DemoCitationResolver.Resolve(
            "库存来自商品服务 [来源 2]，价格也来自商品服务 [来源 1] [来源 2] [来源 9]。",
            sourceCount: 3);
        Assert.Equal([2, 1], result);
    }

    [Fact]
    public void Resolve_ReturnsEmptyWhenThereAreNoSourcesOrNoMarkers()
    {
        Assert.Empty(DemoCitationResolver.Resolve("普通回答", sourceCount: 3));
        Assert.Empty(DemoCitationResolver.Resolve("回答 [来源 1]", sourceCount: 0));
    }

    [Fact]
    public void Resolve_IgnoresMalformedAndOutOfRangeMarkers()
    {
        var result = DemoCitationResolver.Resolve("[来源 0] [来源 x] [来源 4] [来源 1]", sourceCount: 2);
        Assert.Equal([1], result);
    }

    [Fact]
    public void Resolve_IgnoresDetachedCitationOnlyLines()
    {
        var result = DemoCitationResolver.Resolve("回答正文。\n\n[来源 1]\n[来源 2]", sourceCount: 2);
        Assert.Empty(result);
    }

    [Fact]
    public void Resolve_AllowsTheSameSourceToSupportMultipleSentences()
    {
        var result = DemoCitationResolver.Resolve(
            "第一项事实 [来源 1]。第二项事实 [来源 1]。",
            sourceCount: 1);
        Assert.Equal([1], result);
    }

    [Fact]
    public void Resolve_DoesNotInferCitationValidityFromAbstentionWording()
    {
        var result = DemoCitationResolver.Resolve("现有资料未说明这一点 [来源 1]。", sourceCount: 1);
        Assert.Equal([1], result);
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_RemovesMalformedOutOfRangeAndDetachedMarkers()
    {
        var result = DemoCitationResolver.RemoveInvalidCitationMarkers(
            "有效事实 [来源 1]。无效来源 [来源 8]。\n\n[来源 2]\n[来源 x]",
            sourceCount: 2);
        Assert.Equal("有效事实 [来源 1]。无效来源 。", result);
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_PreservesRepeatedValidMarkers()
    {
        const string answer = "第一句 [来源 1]。第二句 [来源 1]。";
        Assert.Equal(answer, DemoCitationResolver.RemoveInvalidCitationMarkers(answer, sourceCount: 1));
    }

    [Fact]
    public void RemoveInvalidCitationMarkers_DoesNotRemoveMarkersBasedOnNaturalLanguagePhrases()
    {
        const string answer = "资料未说明支付失败后的状态 [来源 1]。";
        Assert.Equal(answer, DemoCitationResolver.RemoveInvalidCitationMarkers(answer, sourceCount: 1));
    }
}
