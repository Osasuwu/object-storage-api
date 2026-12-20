using Microsoft.EntityFrameworkCore;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class ObjectRepository(ObjectStorageDbContext db) : IObjectRepository
{
    public async Task<IReadOnlyList<StoredObject>> ListAsync(Guid bucketId, CancellationToken cancellationToken) =>
        await db.Objects.AsNoTracking()
            .Where(o => o.BucketId == bucketId)
            .OrderBy(o => o.Key)
            .ToListAsync(cancellationToken);

    public Task<StoredObject?> GetByKeyAsync(Guid bucketId, string key, CancellationToken cancellationToken) =>
        db.Objects.FirstOrDefaultAsync(o => o.BucketId == bucketId && o.Key == key, cancellationToken);

    public Task<bool> AnyInBucketAsync(Guid bucketId, CancellationToken cancellationToken) =>
        db.Objects.AnyAsync(o => o.BucketId == bucketId, cancellationToken);

    public async Task AddAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        db.Objects.Add(storedObject);
        await db.SaveChangesTranslatingDuplicatesAsync(cancellationToken);
    }

    public Task UpdateAsync(StoredObject storedObject, CancellationToken cancellationToken) =>
        db.SaveChangesTranslatingDuplicatesAsync(cancellationToken);

    public async Task DeleteAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        db.Objects.Remove(storedObject);
        await db.SaveChangesAsync(cancellationToken);
    }
}
