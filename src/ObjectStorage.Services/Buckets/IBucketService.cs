namespace ObjectStorage.Services.Buckets;

public interface IBucketService
{
    Task<IReadOnlyList<BucketResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<BucketResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<BucketResponse> CreateAsync(CreateBucketRequest request, CancellationToken cancellationToken);

    Task<BucketResponse> UpdateAsync(Guid id, UpdateBucketRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes the bucket; a non-empty one only with <paramref name="force"/>, together with its objects.</summary>
    Task DeleteAsync(Guid id, bool force, CancellationToken cancellationToken);
}
