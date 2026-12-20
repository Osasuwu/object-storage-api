using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public interface IObjectRepository
{
    Task<IReadOnlyList<StoredObject>> ListAsync(Guid bucketId, CancellationToken cancellationToken);

    Task<StoredObject?> GetByKeyAsync(Guid bucketId, string key, CancellationToken cancellationToken);

    Task<bool> AnyInBucketAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <exception cref="DuplicateKeyException">An object with the same key already exists in the bucket.</exception>
    Task AddAsync(StoredObject storedObject, CancellationToken cancellationToken);

    Task UpdateAsync(StoredObject storedObject, CancellationToken cancellationToken);

    Task DeleteAsync(StoredObject storedObject, CancellationToken cancellationToken);
}
