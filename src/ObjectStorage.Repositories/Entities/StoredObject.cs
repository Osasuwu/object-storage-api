namespace ObjectStorage.Repositories.Entities;

/// <summary>
/// Metadata of an object stored in a bucket. The content itself lives on disk at
/// <see cref="StoragePath"/>; the database holds only what is needed to find and describe it.
/// </summary>
public class StoredObject
{
    public Guid Id { get; set; }

    public Guid BucketId { get; set; }

    public Bucket? Bucket { get; set; }

    /// <summary>Object key, unique within its bucket.</summary>
    public string Key { get; set; } = string.Empty;

    public long Size { get; set; }

    public string ContentType { get; set; } = string.Empty;

    /// <summary>Path of the content file, relative to the storage root.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
