namespace ObjectStorage.Repositories.Entities;

/// <summary>A named container for stored objects.</summary>
public class Bucket
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
