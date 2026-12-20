namespace ObjectStorage.Services.Buckets;

/// <summary>Request to create a bucket.</summary>
/// <param name="Name">3–63 characters: lowercase Latin letters, digits and hyphens; starts and ends with a letter or digit.</param>
/// <param name="QuotaBytes">Upper limit of the bucket's size in bytes, counting every version; omit or null for no limit.</param>
public record CreateBucketRequest(string Name, long? QuotaBytes = null);

/// <summary>Request to update a bucket; replaces both fields.</summary>
/// <param name="Name">New bucket name, same rules as on creation.</param>
/// <param name="QuotaBytes">New quota in bytes; omit or null to remove the limit.</param>
public record UpdateBucketRequest(string Name, long? QuotaBytes = null);

/// <summary>A bucket as returned by the API.</summary>
/// <param name="Id">Bucket id.</param>
/// <param name="Name">Bucket name.</param>
/// <param name="QuotaBytes">Size limit in bytes, or null when the bucket has none.</param>
/// <param name="UsedBytes">Space taken by the bucket: the sizes of all versions of all its objects.</param>
/// <param name="CreatedAt">When the bucket was created.</param>
/// <param name="UpdatedAt">When the bucket was last changed.</param>
public record BucketResponse(
    Guid Id, string Name, long? QuotaBytes, long UsedBytes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
