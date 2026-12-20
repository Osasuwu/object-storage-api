namespace ObjectStorage.Repositories.Files;

/// <summary>
/// Files on the local disk: <c>{root}/{bucketId}/{random name}</c>. One folder per bucket makes
/// deleting a bucket's content a single directory removal.
/// </summary>
public class LocalFileStorage : IFileStorage
{
    private const int BufferSize = 81920;
    private readonly string _root;

    public LocalFileStorage(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    public async Task<SavedFile> SaveAsync(Guid bucketId, Stream content, CancellationToken cancellationToken)
    {
        var relative = Path.Combine(bucketId.ToString("N"), Guid.NewGuid().ToString("N")).Replace('\\', '/');
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        try
        {
            await using var file = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                BufferSize, FileOptions.Asynchronous);
            await content.CopyToAsync(file, BufferSize, cancellationToken);
            return new SavedFile(relative, file.Length);
        }
        catch
        {
            File.Delete(full);
            throw;
        }
    }

    public Stream OpenRead(string path) =>
        new FileStream(Resolve(path), FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous);

    public Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        File.Delete(Resolve(path));
        return Task.CompletedTask;
    }

    public Task DeleteBucketAsync(Guid bucketId, CancellationToken cancellationToken)
    {
        var directory = Resolve(bucketId.ToString("N"));
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        return Task.CompletedTask;
    }

    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Storage path escapes the storage root.");
        }

        return full;
    }
}
