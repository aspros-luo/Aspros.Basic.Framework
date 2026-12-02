using Aspros.Base.Framework.RAG.Models;
using Microsoft.EntityFrameworkCore;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Demo-only document lifecycle endpoints. SQL is committed before external file cleanup;
/// the cleanup worker retries idempotently so a process crash cannot orphan stored files.
/// </summary>
public static class DemoDocumentLifecycleEndpoints
{
    private const string DemoTenantId = "demo-tenant";

    public static WebApplication MapDocumentLifecycleEndpoints(this WebApplication app)
    {
        app.MapPost("/api/documents/{documentId:guid}/versions", UploadNewVersionAsync);
        app.MapDelete("/api/documents/{documentId:guid}", DeleteDocumentAsync);
        return app;
    }

    private static async Task<IResult> UploadNewVersionAsync(
        Guid documentId,
        HttpRequest request,
        DemoRagDbContext db,
        DemoDocumentStorage storage,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Results.BadRequest(new { error = "Use multipart/form-data with a file field named 'file'." });
        }

        DemoDocumentUploadLimits.Apply(request);
        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return Results.BadRequest(new { error = "A non-empty file field named 'file' is required." });
        }

        if (file.Length > DemoDocumentUploadLimits.MaxFileBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!DemoDocumentFormats.TryGetMediaType(extension, out var mediaType))
        {
            return Results.BadRequest(new { error = "Supported formats are .txt, .md, .markdown, .pdf, .docx, and .xlsx." });
        }

        var documentExists = await db.Set<Document>()
            .AnyAsync(item => item.Id == documentId && item.TenantId == DemoTenantId, cancellationToken);
        if (!documentExists)
        {
            return Results.NotFound(new { error = "Document not found." });
        }

        StoredDocument stored;
        await using (var input = file.OpenReadStream())
        {
            try
            {
                stored = await storage.SaveAsync(input, extension, cancellationToken);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var document = await db.Set<Document>()
                .SingleOrDefaultAsync(item =>
                    item.Id == documentId &&
                    item.TenantId == DemoTenantId &&
                    item.Status == DocumentStatus.Active,
                    cancellationToken);

            if (document is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                await storage.DeleteAsync(stored.Key);
                return Results.Conflict(new { error = "The document was deleted or changed. Reload it before uploading another version." });
            }

            if (string.Equals(document.ContentHash, stored.ContentHash, StringComparison.OrdinalIgnoreCase))
            {
                await transaction.RollbackAsync(cancellationToken);
                await storage.DeleteAsync(stored.Key);
                return Results.Ok(new
                {
                    documentId = document.Id,
                    document.CurrentVersionId,
                    document.CurrentVersionNumber,
                    unchanged = true
                });
            }

            if (document.CurrentVersionId is not Guid currentVersionId)
            {
                await transaction.RollbackAsync(cancellationToken);
                await storage.DeleteAsync(stored.Key);
                return Results.Conflict(new { error = "The document has no current version." });
            }

            var previousVersion = await db.Set<DocumentVersion>()
                .SingleAsync(item => item.Id == currentVersionId && item.DocumentId == document.Id, cancellationToken);
            var version = DocumentVersion.Create(
                document.Id,
                checked(document.CurrentVersionNumber + 1),
                stored.ContentHash,
                mediaType,
                stored.Key,
                previousVersion.ChunkingProfileVersion);

            previousVersion.MarkSuperseded();
            document.SetCurrentVersion(version);

            var job = IngestionJob.Create(
                document.TenantId,
                document.KnowledgeBaseId,
                document.Id,
                version.Id,
                $"ingest:{document.Id:N}:v{version.VersionNumber}");

            await AddFileCleanupRecordAsync(db, previousVersion.SourceUri, cancellationToken);
            db.Add(version);
            db.Add(job);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Results.Accepted($"/api/ingestion-jobs/{job.Id}", new
            {
                documentId = document.Id,
                versionId = version.Id,
                version.VersionNumber,
                jobId = job.Id,
                job.Status,
                stored.ContentHash,
                previousVersionRetainedInIndexUntilReplacementActivates = document.ActiveIndexGenerationId is not null
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            await storage.DeleteAsync(stored.Key);
            return Results.Conflict(new { error = "The document changed concurrently. Retry with the latest version." });
        }
        catch
        {
            await storage.DeleteAsync(stored.Key);
            throw;
        }
    }

    private static async Task<IResult> DeleteDocumentAsync(
        Guid documentId,
        DemoRagDbContext db,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var document = await db.Set<Document>()
            .SingleOrDefaultAsync(item => item.Id == documentId && item.TenantId == DemoTenantId, cancellationToken);

        if (document is null)
        {
            return Results.NotFound(new { error = "Document not found." });
        }

        if (document.Status == DocumentStatus.Deleted)
        {
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        }

        var activeGeneration = document.ActiveIndexGenerationId is Guid activeGenerationId
            ? await db.Set<IndexGeneration>().SingleOrDefaultAsync(
                item => item.Id == activeGenerationId && item.DocumentId == document.Id,
                cancellationToken)
            : null;

        var storageKeys = await db.Set<DocumentVersion>()
            .Where(version => version.DocumentId == document.Id)
            .Select(version => version.SourceUri)
            .Distinct()
            .ToListAsync(cancellationToken);

        document.MarkDeleted();
        if (activeGeneration?.Status == IndexGenerationStatus.Active)
        {
            activeGeneration.Retire();
        }

        foreach (var storageKey in storageKeys)
        {
            await AddFileCleanupRecordAsync(db, storageKey, cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.Conflict(new { error = "The document changed concurrently. Retry the delete operation." });
        }
    }

    private static async Task AddFileCleanupRecordAsync(
        DemoRagDbContext db,
        string storageKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return;
        }

        var exists = await db.Set<DemoDocumentFileCleanupRecord>()
            .AnyAsync(record => record.StorageKey == storageKey, cancellationToken);
        if (!exists)
        {
            db.Add(new DemoDocumentFileCleanupRecord { StorageKey = storageKey });
        }
    }
}
