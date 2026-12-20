namespace ObjectStorage.Repositories.Entities;

/// <summary>
/// An object in a bucket: a key with one or more versions. The current content is the version
/// with the highest <see cref="ObjectVersion.Number"/>.
/// </summary>
public class StoredObject
{
    public Guid Id { get; set; }

    public Guid BucketId { get; set; }

    public Bucket? Bucket { get; set; }

    /// <summary>Object key, unique within its bucket.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>When the key was first uploaded.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    public List<ObjectVersion> Versions { get; set; } = [];
}
