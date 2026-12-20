using ObjectStorage.Repositories.Entities;
using ObjectStorage.Services.Buckets;
using ObjectStorage.Services.Errors;
using ObjectStorage.Tests.Fakes;

namespace ObjectStorage.Tests.Buckets;

public class BucketQuotaTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly InMemoryBucketRepository _buckets = new();
    private readonly InMemoryObjectRepository _objects = new();
    private readonly BucketService _service;

    public BucketQuotaTests() =>
        _service = new BucketService(_buckets, _objects, new InMemoryFileStorage(), new FixedTimeProvider(T0));

    [Fact]
    public async Task Bucket_is_created_with_a_quota_or_without_one()
    {
        var limited = await _service.CreateAsync(new CreateBucketRequest("limited", QuotaBytes: 1000), Ct);
        var unlimited = await _service.CreateAsync(new CreateBucketRequest("unlimited"), Ct);

        Assert.Equal((1000L, 0L), (limited.QuotaBytes, limited.UsedBytes));
        Assert.Null(unlimited.QuotaBytes);
        Assert.Equal(1000L, _buckets.Items.Single(b => b.Name == "limited").QuotaBytes);
    }

    [Fact]
    public async Task Negative_quota_fails_validation_on_create_and_on_update()
    {
        var created = await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateAsync(new CreateBucketRequest("photos", QuotaBytes: -1), Ct));
        var bucket = await _service.CreateAsync(new CreateBucketRequest("photos", QuotaBytes: 10), Ct);
        var updated = await Assert.ThrowsAsync<ValidationException>(
            () => _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("photos", QuotaBytes: -1), Ct));

        Assert.Equal(["Quota must not be negative."], created.Errors["quotaBytes"]);
        Assert.Equal(["Quota must not be negative."], updated.Errors["quotaBytes"]);
        Assert.Equal(10L, _buckets.Items.Single().QuotaBytes);
    }

    [Fact]
    public async Task Zero_quota_is_allowed()
    {
        var bucket = await _service.CreateAsync(new CreateBucketRequest("frozen", QuotaBytes: 0), Ct);

        Assert.Equal(0L, bucket.QuotaBytes);
    }

    [Fact]
    public async Task Update_sets_and_removes_the_quota()
    {
        var bucket = await _service.CreateAsync(new CreateBucketRequest("photos"), Ct);

        var limited = await _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("photos", QuotaBytes: 500), Ct);
        var unlimited = await _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("photos"), Ct);

        Assert.Equal(500L, limited.QuotaBytes);
        Assert.Null(unlimited.QuotaBytes);
    }

    [Fact]
    public async Task Used_space_is_the_sum_of_all_versions_of_all_objects_of_the_bucket()
    {
        var bucket = await _service.CreateAsync(new CreateBucketRequest("photos"), Ct);
        var other = await _service.CreateAsync(new CreateBucketRequest("other"), Ct);
        SeedObject(bucket.Id, "a.jpg", 100, 20);
        SeedObject(bucket.Id, "b.jpg", 3);
        SeedObject(other.Id, "c.jpg", 7000);

        var one = await _service.GetByIdAsync(bucket.Id, Ct);
        var all = await _service.GetAllAsync(Ct);

        Assert.Equal(123L, one.UsedBytes);
        Assert.Equal([("other", 7000L), ("photos", 123L)], all.Select(b => (b.Name, b.UsedBytes)));
    }

    [Fact]
    public async Task Quota_below_the_used_space_is_a_conflict_and_changes_nothing()
    {
        var bucket = await _service.CreateAsync(new CreateBucketRequest("photos", QuotaBytes: 1000), Ct);
        SeedObject(bucket.Id, "a.jpg", 100, 20);

        var error = await Assert.ThrowsAsync<ConflictException>(
            () => _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("renamed", QuotaBytes: 119), Ct));

        Assert.Equal("Quota of 119 bytes is below the 120 bytes bucket 'photos' already uses.", error.Detail);
        Assert.Equal([("quotaBytes", 119L), ("usedBytes", 120L)], error.Extensions.Select(e => (e.Key, (long)e.Value!)));
        var stored = _buckets.Items.Single();
        Assert.Equal(("photos", 1000L), (stored.Name, stored.QuotaBytes));
    }

    [Fact]
    public async Task Quota_equal_to_the_used_space_is_accepted()
    {
        var bucket = await _service.CreateAsync(new CreateBucketRequest("photos"), Ct);
        SeedObject(bucket.Id, "a.jpg", 100, 20);

        var updated = await _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("photos", QuotaBytes: 120), Ct);

        Assert.Equal((120L, 120L), (updated.QuotaBytes, updated.UsedBytes));
    }

    private void SeedObject(Guid bucketId, string key, params long[] versionSizes)
    {
        var stored = new StoredObject { Id = Guid.NewGuid(), BucketId = bucketId, Key = key, CreatedAt = T0 };
        for (var i = 0; i < versionSizes.Length; i++)
        {
            stored.Versions.Add(new ObjectVersion
            {
                Id = Guid.NewGuid(),
                ObjectId = stored.Id,
                Number = i + 1,
                Size = versionSizes[i],
                ContentType = "image/jpeg",
                StoragePath = $"{bucketId:N}/{Guid.NewGuid():N}",
                CreatedAt = T0,
            });
        }

        _objects.Items.Add(stored);
    }
}
