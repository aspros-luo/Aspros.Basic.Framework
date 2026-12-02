using Microsoft.EntityFrameworkCore;
using Aspros.Base.Framework.RAG.Models;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Schedules source files for versions that are no longer current and are not backing
/// an active index generation. A last-known-good source remains available until replacement
/// activation commits.
/// </summary>
public static class DemoDocumentFileCleanupScheduler
{
    public static async Task ScheduleSupersededVersionFilesAsync(
        DemoRagDbContext db,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var document = await db.Set<Document>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);

        // Deleted documents are handled by the explicit delete lifecycle transaction,
        // which schedules every version's source file.
        if (document is null ||
            document.Status == DocumentStatus.Deleted ||
            document.CurrentVersionId is not Guid currentVersionId)
        {
            return;
        }

        var eligibleStorageKeys = await db.Set<DocumentVersion>()
            .AsNoTracking()
            .Where(version =>
                version.DocumentId == documentId &&
                version.Id != currentVersionId &&
                !db.Set<IndexGeneration>().Any(generation =>
                    generation.DocumentVersionId == version.Id &&
                    generation.Status == IndexGenerationStatus.Active))
            .Select(version => version.SourceUri)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var storageKey in eligibleStorageKeys)
        {
            var alreadyScheduled = await db.Set<DemoDocumentFileCleanupRecord>()
                .AnyAsync(record => record.StorageKey == storageKey, cancellationToken);
            if (!alreadyScheduled)
            {
                db.Add(new DemoDocumentFileCleanupRecord { StorageKey = storageKey });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
