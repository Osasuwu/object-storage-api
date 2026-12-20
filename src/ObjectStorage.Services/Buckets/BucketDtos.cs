namespace ObjectStorage.Services.Buckets;

/// <summary>Request to create a bucket.</summary>
/// <param name="Name">3–63 characters: lowercase Latin letters, digits and hyphens; starts and ends with a letter or digit.</param>
public record CreateBucketRequest(string Name);

/// <summary>Request to update a bucket.</summary>
/// <param name="Name">New bucket name, same rules as on creation.</param>
public record UpdateBucketRequest(string Name);

/// <summary>A bucket as returned by the API.</summary>
public record BucketResponse(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
