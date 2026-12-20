using ObjectStorage.Repositories.Files;

namespace ObjectStorage.Tests.Fakes;

/// <summary>Keeps file content in memory, keyed by storage path.</summary>
public class InMemoryFileStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public List<Guid> DeletedBuckets { get; } = [];

    public async Task<SavedFile> SaveAsync(Guid bucketId, Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var path = $"{bucketId:N}/{Guid.NewGuid():N}";
        Files[path] = buffer.ToArray();
        return new SavedFile(path, buffer.Length);
    }

    public Stream OpenRead(string path) =>
        Files.TryGetValue(path, out var bytes) ? new MemoryStream(bytes, writable: false) : throw new FileNotFoundException(path);

    public Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        Files.Remove(path);
        return Task.CompletedTask;
    }

    public Task DeleteBucketAsync(Guid bucketId, CancellationToken cancellationToken)
    {
        DeletedBuckets.Add(bucketId);
        foreach (var path in Files.Keys.Where(p => p.StartsWith($"{bucketId:N}/", StringComparison.Ordinal)).ToList())
        {
            Files.Remove(path);
        }

        return Task.CompletedTask;
    }
}
