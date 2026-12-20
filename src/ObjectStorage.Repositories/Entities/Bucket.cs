namespace ObjectStorage.Repositories.Entities;

/// <summary>A named container for stored objects.</summary>
public class Bucket
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Size limit in bytes over all versions of all objects; null means no limit.</summary>
    public long? QuotaBytes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
