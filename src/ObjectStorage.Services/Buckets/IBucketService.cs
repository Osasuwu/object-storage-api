namespace ObjectStorage.Services.Buckets;

public interface IBucketService
{
    Task<IReadOnlyList<BucketResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<BucketResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<BucketResponse> CreateAsync(CreateBucketRequest request, CancellationToken cancellationToken);

    Task<BucketResponse> UpdateAsync(Guid id, UpdateBucketRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
