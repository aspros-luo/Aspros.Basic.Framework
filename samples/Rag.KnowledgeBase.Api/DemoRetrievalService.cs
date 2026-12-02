using Aspros.Base.Framework.RAG.Models;
using RagKnowledgeBase = global::Aspros.Base.Framework.RAG.Models.KnowledgeBase;
using Microsoft.EntityFrameworkCore;

namespace Rag.KnowledgeBase.Api;

public sealed record DemoRetrievedChunk(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentTitle,
    string Content,
    string? SourceLocation,
    float Score)
{
    public int? PageNumber { get; init; }
    public string? SectionTitle { get; init; }
}

public sealed class DemoRetrievalService(
    DemoRagDbContext dbContext,
    DemoAiClient aiClient,
    DemoVectorStore vectorStore)
{
    private const int CandidateMultiplier = 4;
    private const int MaximumCandidateTake = 50;

    /// <summary>
    /// Returns the final vector-search results. Candidate retrieval deliberately happens
    /// first with a wider pool so a reranker can later operate before final truncation.
    /// </summary>
    public async Task<IReadOnlyList<DemoRetrievedChunk>> SearchAsync(
        Guid knowledgeBaseId,
        string query,
        int take,
        CancellationToken cancellationToken)
    {
        var finalTake = Math.Clamp(take, 1, 20);
        var candidateTake = Math.Clamp(
            finalTake * CandidateMultiplier,
            10,
            MaximumCandidateTake);

        var candidates = await SearchCandidatesAsync(
            knowledgeBaseId, query, candidateTake, cancellationToken);

        return candidates.Take(finalTake).ToArray();
    }

    /// <summary>
    /// Retrieves and validates a wider candidate pool without applying the final result
    /// limit. Reranking must run on this result, never on SearchAsync's truncated output.
    /// SQL remains the source of truth for tenant, document version, and active generation.
    /// </summary>
    public async Task<IReadOnlyList<DemoRetrievedChunk>> SearchCandidatesAsync(
        Guid knowledgeBaseId,
        string query,
        int candidateTake,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        const string tenantId = "demo-tenant";
        var knowledgeBaseExists = await dbContext.Set<RagKnowledgeBase>()
            .AnyAsync(x => x.Id == knowledgeBaseId &&
                           x.TenantId == tenantId &&
                           !x.IsArchived,
                cancellationToken);
        if (!knowledgeBaseExists)
        {
            return [];
        }

        var boundedCandidateTake = Math.Clamp(candidateTake, 1, MaximumCandidateTake);
        var queryVectors = await aiClient.GenerateEmbeddingsAsync([query], cancellationToken);
        var vectorMatches = await vectorStore.SearchAsync(
            tenantId,
            knowledgeBaseId,
            aiClient.EmbeddingModelKey,
            queryVectors[0],
            boundedCandidateTake,
            cancellationToken);
        if (vectorMatches.Count == 0)
        {
            return [];
        }

        // Keep generation in the candidate key. During blue-green rebuilds, Qdrant
        // intentionally contains the same chunk in both old and new generations; collapsing
        // by ChunkId before checking SQL could retain an inactive generation's score and
        // accidentally discard the active generation's valid match.
        var scores = vectorMatches
            .GroupBy(x => (x.ChunkId, x.IndexGenerationId))
            .ToDictionary(group => group.Key, group => group.Max(x => x.Score));

        return await ResolveActiveCandidatesAsync(
            dbContext,
            tenantId,
            knowledgeBaseId,
            scores,
            cancellationToken);
    }

    /// <summary>
    /// Resolves vector candidates against relational source-of-truth state.
    /// A candidate is valid only when its knowledge base is available, its document is active,
    /// and the selected Active generation belongs to the exact tenant/knowledge base/document
    /// and chunk version. During a rebuild, that generation may intentionally reference the
    /// previous document version until its replacement is activated.
    /// No final Top-N truncation is performed here.
    /// </summary>
    public static async Task<IReadOnlyList<DemoRetrievedChunk>> ResolveActiveCandidatesAsync(
        DemoRagDbContext dbContext,
        string tenantId,
        Guid knowledgeBaseId,
        IReadOnlyDictionary<(Guid ChunkId, Guid GenerationId), float> scores,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(scores);

        if (scores.Count == 0)
        {
            return [];
        }

        var chunkIds = scores.Keys.Select(key => key.ChunkId).Distinct().ToArray();
        var rows = await (
            from chunk in dbContext.Set<DocumentChunk>().AsNoTracking()
            join document in dbContext.Set<Document>().AsNoTracking()
                on chunk.DocumentId equals document.Id
            where chunkIds.Contains(chunk.Id) &&
                  chunk.TenantId == tenantId &&
                  chunk.KnowledgeBaseId == knowledgeBaseId &&
                  document.TenantId == tenantId &&
                  document.KnowledgeBaseId == knowledgeBaseId &&
                  document.Status == DocumentStatus.Active &&
                  document.ActiveIndexGenerationId != null &&
                  dbContext.Set<RagKnowledgeBase>().Any(knowledgeBase =>
                      knowledgeBase.Id == knowledgeBaseId &&
                      knowledgeBase.TenantId == tenantId &&
                      !knowledgeBase.IsArchived) &&
                  dbContext.Set<IndexGeneration>().Any(generation =>
                      generation.Id == document.ActiveIndexGenerationId &&
                      generation.Status == IndexGenerationStatus.Active &&
                      generation.TenantId == tenantId &&
                      generation.KnowledgeBaseId == knowledgeBaseId &&
                      generation.DocumentId == document.Id &&
                      generation.DocumentVersionId == chunk.DocumentVersionId)
            select new
            {
                chunk.Id,
                chunk.DocumentId,
                document.Title,
                chunk.Content,
                chunk.PageNumber,
                chunk.SectionTitle,
                chunk.SourceLocation,
                document.ActiveIndexGenerationId
            }).ToListAsync(cancellationToken);

        return rows
            .Where(row => row.ActiveIndexGenerationId is Guid activeGenerationId &&
                          scores.ContainsKey((row.Id, activeGenerationId)))
            .Select(row =>
            {
                var activeGenerationId = row.ActiveIndexGenerationId!.Value;
                return new DemoRetrievedChunk(
                    row.Id,
                    row.DocumentId,
                    row.Title,
                    row.Content,
                    row.SourceLocation,
                    scores[(row.Id, activeGenerationId)])
                {
                    PageNumber = row.PageNumber,
                    SectionTitle = row.SectionTitle
                };
            })
            .OrderByDescending(x => x.Score)
            .ToArray();
    }

    /// <summary>
    /// Backward-compatible final Top-N resolver for existing callers and tests.
    /// Candidate resolution itself remains untruncated in ResolveActiveCandidatesAsync.
    /// </summary>
    public static async Task<IReadOnlyList<DemoRetrievedChunk>> ResolveActiveMatchesAsync(
        DemoRagDbContext dbContext,
        string tenantId,
        Guid knowledgeBaseId,
        IReadOnlyDictionary<(Guid ChunkId, Guid GenerationId), float> scores,
        int take,
        CancellationToken cancellationToken = default)
    {
        var candidates = await ResolveActiveCandidatesAsync(
            dbContext, tenantId, knowledgeBaseId, scores, cancellationToken);

        return candidates.Take(Math.Clamp(take, 1, 20)).ToArray();
    }
}
