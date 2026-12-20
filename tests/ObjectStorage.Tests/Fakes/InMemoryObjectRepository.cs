using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Tests.Fakes;

/// <summary>Stands in for the PostgreSQL object repository.</summary>
public class InMemoryObjectRepository : IObjectRepository
{
    public List<StoredObject> Items { get; } = [];

    /// <summary>When set, the next write throws this exception instead of storing anything.</summary>
    public Exception? FailNextWrite { get; set; }

    public Task<IReadOnlyList<StoredObject>> ListAsync(Guid bucketId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StoredObject>>(
            Items.Where(o => o.BucketId == bucketId).OrderBy(o => o.Key, StringComparer.Ordinal).ToList());

    public Task<StoredObject?> GetByKeyAsync(Guid bucketId, string key, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(o => o.BucketId == bucketId && o.Key == key));

    public Task<bool> AnyInBucketAsync(Guid bucketId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Any(o => o.BucketId == bucketId));

    public Task<long> GetUsedBytesAsync(Guid bucketId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Where(o => o.BucketId == bucketId).SelectMany(o => o.Versions).Sum(v => v.Size));

    public Task<IReadOnlyDictionary<Guid, long>> GetUsedBytesByBucketAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, long>>(Items
            .GroupBy(o => o.BucketId)
            .ToDictionary(g => g.Key, g => g.SelectMany(o => o.Versions).Sum(v => v.Size)));

    public Task AddAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        ThrowIfFailureRequested();
        Items.Add(storedObject);
        return Task.CompletedTask;
    }

    // Mirrors the unique (object_id, number) index of the real table.
    public Task AddVersionAsync(ObjectVersion version, CancellationToken cancellationToken)
    {
        ThrowIfFailureRequested();
        var owner = Items.Single(o => o.Id == version.ObjectId);
        if (owner.Versions.Any(v => v.Number == version.Number))
        {
            throw new DuplicateKeyException("duplicate version number", new Exception());
        }

        owner.Versions.Add(version);
        return Task.CompletedTask;
    }

    public Task DeleteVersionAsync(ObjectVersion version, CancellationToken cancellationToken)
    {
        Items.Single(o => o.Id == version.ObjectId).Versions.Remove(version);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(StoredObject storedObject, CancellationToken cancellationToken)
    {
        Items.Remove(storedObject);
        return Task.CompletedTask;
    }

    private void ThrowIfFailureRequested()
    {
        if (FailNextWrite is { } failure)
        {
            FailNextWrite = null;
            throw failure;
        }
    }
}
