namespace Rag.KnowledgeBase.Api;

/// <summary>
/// Durable cleanup outbox for demo-owned document files.
/// A null completion timestamp means the storage key still needs deletion.
/// </summary>
public sealed class DemoDocumentFileCleanupRecord
{
    public string StorageKey { get; set; } = string.Empty;
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
