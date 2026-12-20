using Microsoft.EntityFrameworkCore;
using Npgsql;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class BucketRepository(ObjectStorageDbContext db) : IBucketRepository
{
    public async Task<IReadOnlyList<Bucket>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Buckets.AsNoTracking().OrderBy(b => b.Name).ToListAsync(cancellationToken);

    public Task<Bucket?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Buckets.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        db.Buckets.AnyAsync(b => b.Name == name && (excludeId == null || b.Id != excludeId), cancellationToken);

    public async Task AddAsync(Bucket bucket, CancellationToken cancellationToken)
    {
        db.Buckets.Add(bucket);
        await SaveAsync(cancellationToken);
    }

    public Task UpdateAsync(Bucket bucket, CancellationToken cancellationToken) => SaveAsync(cancellationToken);

    public async Task DeleteAsync(Bucket bucket, CancellationToken cancellationToken)
    {
        db.Buckets.Remove(bucket);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new DuplicateKeyException("A unique constraint was violated.", ex);
        }
    }
}
