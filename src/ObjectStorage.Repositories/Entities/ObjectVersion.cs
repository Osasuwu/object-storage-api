namespace ObjectStorage.Repositories.Entities;

/// <summary>
/// One uploaded content of an object. The content itself lives on disk at <see cref="StoragePath"/>;
/// the database holds only what is needed to find and describe it.
/// </summary>
public class ObjectVersion
{
    public Guid Id { get; set; }

    public Guid ObjectId { get; set; }

    public StoredObject? Object { get; set; }

    /// <summary>Sequence number within the object, starting at 1; a new version gets one above the highest existing number.</summary>
    public int Number { get; set; }

    public long Size { get; set; }

    public string ContentType { get; set; } = string.Empty;

    /// <summary>Path of the content file, relative to the storage root.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
