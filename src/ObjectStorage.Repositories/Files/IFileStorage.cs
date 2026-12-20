namespace ObjectStorage.Repositories.Files;

/// <summary>A file written to storage: its path relative to the storage root and its size in bytes.</summary>
public record SavedFile(string Path, long Size);

/// <summary>
/// Stores object content. File names are generated, never derived from object keys, so a key
/// cannot point outside the storage root.
/// </summary>
public interface IFileStorage
{
    /// <summary>Writes the stream to a new file of the bucket. A partially written file is removed on failure.</summary>
    Task<SavedFile> SaveAsync(Guid bucketId, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens a stored file for reading.</summary>
    /// <exception cref="FileNotFoundException">The file is missing.</exception>
    Stream OpenRead(string path);

    /// <summary>Deletes a stored file; a missing file is not an error.</summary>
    Task DeleteAsync(string path, CancellationToken cancellationToken);

    /// <summary>Deletes every file of the bucket.</summary>
    Task DeleteBucketAsync(Guid bucketId, CancellationToken cancellationToken);
}
