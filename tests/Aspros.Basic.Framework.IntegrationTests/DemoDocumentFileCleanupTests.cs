using Aspros.Base.Framework.RAG.EntityFrameworkCore;
using Aspros.Base.Framework.RAG.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Rag.KnowledgeBase.Api;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class DemoDocumentFileCleanupTests
{
    [Fact]
    public async Task SupersededSourceIsRetainedUntilReplacementGenerationActivates()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<DemoRagDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new DemoRagDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var knowledgeBase = KnowledgeBase.Create("tenant-a", "engineering");
        var document = Document.Create(
            "tenant-a", knowledgeBase.Id, "Architecture", "documents/v1.md", "hash-v1");
        var firstVersion = DocumentVersion.Create(
            document.Id, 1, "hash-v1", "text/markdown", "documents/v1.md", "paragraph-v1");
        document.SetCurrentVersion(firstVersion);

        var firstJob = IngestionJob.Create(
            "tenant-a", knowledgeBase.Id, document.Id, firstVersion.Id, "ingest-v1");
        var firstGeneration = IndexGeneration.Create(
            firstJob, "embedding-v1", 768, "paragraph-v1");
        firstGeneration.Activate();
        document.SetActiveIndexGeneration(firstGeneration);

        var secondVersion = DocumentVersion.Create(
            document.Id, 2, "hash-v2", "text/markdown", "documents/v2.md", "paragraph-v1");
        firstVersion.MarkSuperseded();
        document.SetCurrentVersion(secondVersion);

        var secondJob = IngestionJob.Create(
            "tenant-a", knowledgeBase.Id, document.Id, secondVersion.Id, "ingest-v2");
        var secondGeneration = IndexGeneration.Create(
            secondJob, "embedding-v1", 768, "paragraph-v1");

        db.AddRange(
            knowledgeBase,
            document,
            firstVersion,
            secondVersion,
            firstJob,
            firstGeneration,
            secondJob,
            secondGeneration);
        await db.SaveChangesAsync();

        // While v2 is pending (or has failed), v1 still backs the last-known-good index.
        await DemoDocumentFileCleanupScheduler.ScheduleSupersededVersionFilesAsync(
            db, document.Id);
        Assert.Empty(await db.Set<DemoDocumentFileCleanupRecord>().ToListAsync());

        var activator = new EfCoreIndexGenerationActivator<DemoRagDbContext>(db);
        Assert.True(await activator.ActivateAsync(document.Id, secondGeneration.Id));

        await DemoDocumentFileCleanupScheduler.ScheduleSupersededVersionFilesAsync(
            db, document.Id);

        var cleanup = await db.Set<DemoDocumentFileCleanupRecord>()
            .AsNoTracking()
            .ToListAsync();

        var record = Assert.Single(cleanup);
        Assert.Equal(firstVersion.SourceUri, record.StorageKey);
        Assert.DoesNotContain(cleanup, item => item.StorageKey == secondVersion.SourceUri);
    }
}
