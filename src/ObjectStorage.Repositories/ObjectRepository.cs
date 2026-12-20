using Microsoft.EntityFrameworkCore;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class ObjectRepository(ObjectStorageDbContext db) : IObjectRepository
{
    public async Task<IReadOnlyList<StoredObject>> ListAsync(Guid bucketId, CancellationToken cancellationToken) =>
        await db.Objects.AsNoTracking()
            .Where(o => o.BucketId == bucketId)
            .Include(o => o.Versions.OrderByDescending(v => v.Number).Take(1))
            .OrderBy(o => o.Key)
            .ToListAsync(cancellationToken);

    public Task<StoredObject?> GetByKeyAsync(Guid bucketId, string key, CancellationToken cancellationToken) =>
        db.Objects
            .Include(o => o.Versions)
            .FirstOrDefaultAsync(o => o.BucketId == bucketId && o.Key == key, cancellationToken);

    public Task<bool> AnyInBucketAsync(Guid bucketId, CancellationToken cancellationToken) =>
        db.Objects.AnyAsync(o => o.BucketId == bucketId, cancellationToken);

    public async Task AddAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        db.Objects.Add(storedObject);
        await db.SaveChangesTranslatingDuplicatesAsync(cancellationToken);
    }

    public async Task AddVersionAsync(ObjectVersion version, CancellationToken cancellationToken)
    {
        db.ObjectVersions.Add(version);
        await db.SaveChangesTranslatingDuplicatesAsync(cancellationToken);
    }

    public async Task DeleteVersionAsync(ObjectVersion version, CancellationToken cancellationToken)
    {
        db.ObjectVersions.Remove(version);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        db.Objects.Remove(storedObject);
        await db.SaveChangesAsync(cancellationToken);
    }
}
