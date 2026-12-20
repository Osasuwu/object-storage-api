using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public interface IObjectRepository
{
    /// <summary>Objects of the bucket ordered by key, each with only its latest version loaded.</summary>
    Task<IReadOnlyList<StoredObject>> ListAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <summary>The object with all its versions loaded, or null.</summary>
    Task<StoredObject?> GetByKeyAsync(Guid bucketId, string key, CancellationToken cancellationToken);

    Task<bool> AnyInBucketAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <summary>Sum of the sizes of all versions of all objects in the bucket; 0 when it is empty.</summary>
    Task<long> GetUsedBytesAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <summary>Used bytes per bucket; a bucket without objects is absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, long>> GetUsedBytesByBucketAsync(CancellationToken cancellationToken);

    /// <summary>Adds an object together with the versions in its <see cref="StoredObject.Versions"/>.</summary>
    /// <exception cref="DuplicateKeyException">An object with the same key already exists in the bucket.</exception>
    Task AddAsync(StoredObject storedObject, CancellationToken cancellationToken);

    /// <summary>Adds a version to an existing object.</summary>
    /// <exception cref="DuplicateKeyException">The object already has a version with this number.</exception>
    Task AddVersionAsync(ObjectVersion version, CancellationToken cancellationToken);

    Task DeleteVersionAsync(ObjectVersion version, CancellationToken cancellationToken);

    /// <summary>Deletes the object and all its versions.</summary>
    Task DeleteAsync(StoredObject storedObject, CancellationToken cancellationToken);
}
