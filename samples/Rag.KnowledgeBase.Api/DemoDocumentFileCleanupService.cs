using Microsoft.EntityFrameworkCore;

namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Deletes document files only after the SQL lifecycle transaction commits.
/// Deletion is idempotent and retried until a durable completion receipt is saved.
/// </summary>
public sealed class DemoDocumentFileCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<DemoDocumentFileCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(15);
    private const int BatchSize = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The document file cleanup batch failed.");
            }

            try
            {
                await Task.Delay(PollingInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task CleanupBatchAsync(CancellationToken cancellationToken)
    {
        List<string> storageKeys;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DemoRagDbContext>();
            storageKeys = await db.Set<DemoDocumentFileCleanupRecord>()
                .AsNoTracking()
                .Where(record => record.CompletedAtUtc == null)
                .OrderBy(record => record.StorageKey)
                .Take(BatchSize)
                .Select(record => record.StorageKey)
                .ToListAsync(cancellationToken);
        }

        foreach (var storageKey in storageKeys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<DemoRagDbContext>();
            var storage = services.GetRequiredService<DemoDocumentStorage>();

            var record = await db.Set<DemoDocumentFileCleanupRecord>()
                .SingleOrDefaultAsync(
                    item => item.StorageKey == storageKey && item.CompletedAtUtc == null,
                    cancellationToken);
            if (record is null)
            {
                continue;
            }

            try
            {
                await storage.DeleteAsync(storageKey);
                record.CompletedAtUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Deleted stored document file {StorageKey}.", storageKey);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Could not delete stored document file {StorageKey}; cleanup will be retried.",
                    storageKey);
            }
        }
    }
}
