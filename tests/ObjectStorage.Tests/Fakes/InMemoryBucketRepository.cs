using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Tests.Fakes;

/// <summary>Stands in for the PostgreSQL repository so the service is tested without a database.</summary>
public class InMemoryBucketRepository : IBucketRepository
{
    public List<Bucket> Items { get; } = [];

    /// <summary>When set, the next write fails as a unique-constraint violation would (a lost race).</summary>
    public bool FailNextWriteWithDuplicate { get; set; }

    public Task<IReadOnlyList<Bucket>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Bucket>>(Items.OrderBy(b => b.Name).ToList());

    public Task<Bucket?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(b => b.Id == id));

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Any(b => b.Name == name && b.Id != excludeId));

    public Task AddAsync(Bucket bucket, CancellationToken cancellationToken)
    {
        ThrowIfDuplicateRequested();
        Items.Add(bucket);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Bucket bucket, CancellationToken cancellationToken)
    {
        ThrowIfDuplicateRequested();
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Bucket bucket, CancellationToken cancellationToken)
    {
        Items.Remove(bucket);
        return Task.CompletedTask;
    }

    private void ThrowIfDuplicateRequested()
    {
        if (FailNextWriteWithDuplicate)
        {
            FailNextWriteWithDuplicate = false;
            throw new DuplicateKeyException("duplicate", new Exception());
        }
    }
}
