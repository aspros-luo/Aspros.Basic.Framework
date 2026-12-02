using System.Security.Cryptography;

namespace Rag.KnowledgeBase.Api;

public sealed class DemoDocumentStorage
{
    private const long MaxDocumentBytes = 10 * 1024 * 1024;
    private readonly string _rootPath;

    public DemoDocumentStorage(IHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["Storage:RootPath"] ?? "App_Data/documents";
        _rootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<StoredDocument> SaveAsync(
        Stream source,
        string extension,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (!DemoDocumentFormats.TryGetMediaType(extension, out _))
        {
            throw new ArgumentException("Supported formats are .txt, .md, .markdown, .pdf, .docx, and .xlsx.", nameof(extension));
        }

        await using var buffer = new MemoryStream();
        var copyBuffer = new byte[64 * 1024];
        int bytesRead;
        while ((bytesRead = await source.ReadAsync(copyBuffer, cancellationToken)) > 0)
        {
            if (buffer.Length + bytesRead > MaxDocumentBytes)
                throw new ArgumentException("The maximum document size is 10 MB.", nameof(source));
            await buffer.WriteAsync(copyBuffer.AsMemory(0, bytesRead), cancellationToken);
        }

        if (buffer.Length == 0)
            throw new ArgumentException("The uploaded document is empty.", nameof(source));

        var key = $"{Guid.NewGuid():N}{extension}";
        var path = ResolvePath(key);
        await File.WriteAllBytesAsync(path, buffer.ToArray(), cancellationToken);
        var hash = Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length))));
        return new StoredDocument(key, hash);
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(
            ResolvePath(key), FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 64 * 1024,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key)
    {
        var path = ResolvePath(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string ResolvePath(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.GetFileName(key) != key)
        {
            throw new InvalidOperationException("Invalid document storage key.");
        }

        var path = Path.GetFullPath(Path.Combine(_rootPath, key));
        if (!path.StartsWith(_rootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The document storage key is outside the configured storage root.");
        }

        return path;
    }
}

public sealed record StoredDocument(string Key, string ContentHash);
