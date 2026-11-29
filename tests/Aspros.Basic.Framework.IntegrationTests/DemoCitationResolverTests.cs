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
}
