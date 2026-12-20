using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public interface IBucketRepository
{
    Task<IReadOnlyList<Bucket>> GetAllAsync(CancellationToken cancellationToken);

    Task<Bucket?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken);

    /// <exception cref="DuplicateKeyException">A bucket with the same name already exists.</exception>
    Task AddAsync(Bucket bucket, CancellationToken cancellationToken);

    /// <exception cref="DuplicateKeyException">Another bucket already has the new name.</exception>
    Task UpdateAsync(Bucket bucket, CancellationToken cancellationToken);

    Task DeleteAsync(Bucket bucket, CancellationToken cancellationToken);
}
