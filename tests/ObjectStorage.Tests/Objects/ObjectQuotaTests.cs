using Microsoft.Extensions.Logging.Abstractions;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Services.Errors;
using ObjectStorage.Services.Objects;
using ObjectStorage.Tests.Fakes;

namespace ObjectStorage.Tests.Objects;

public class ObjectQuotaTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly InMemoryBucketRepository _buckets = new();
    private readonly InMemoryObjectRepository _objects = new();
    private readonly InMemoryFileStorage _files = new();
    private readonly ObjectService _service;
    private readonly Bucket _bucket;

    public ObjectQuotaTests()
    {
        _service = new ObjectService(_buckets, _objects, _files, new FixedTimeProvider(T0), NullLogger<ObjectService>.Instance);
        _bucket = new Bucket { Id = Guid.NewGuid(), Name = "docs", QuotaBytes = 10, CreatedAt = T0, UpdatedAt = T0 };
        _buckets.Items.Add(_bucket);
    }

    [Fact]
    public async Task Upload_that_fills_the_quota_exactly_is_accepted()
    {
        await Upload("a.txt", 4);

        var result = await Upload("b.txt", 6);

        Assert.True(result.Created);
        Assert.Equal(2, _files.Files.Count);
    }

    [Fact]
    public async Task Upload_one_byte_over_the_quota_is_rejected_before_the_file_is_written()
    {
        await Upload("a.txt", 4);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Upload("b.txt", 7));

        Assert.Equal(
            "Uploading 7 bytes would exceed the quota of bucket 'docs': 4 of 10 bytes used, 6 left.",
            error.Detail);
        Assert.Equal(
            [("quotaBytes", 10L), ("usedBytes", 4L), ("remainingBytes", 6L), ("attemptedBytes", 7L)],
            error.Extensions.Select(e => (e.Key, (long)e.Value!)));
        Assert.Single(_files.Files);
        Assert.Equal(["a.txt"], _objects.Items.Select(o => o.Key));
    }

    [Fact]
    public async Task New_version_counts_against_the_quota_together_with_the_old_ones()
    {
        await Upload("a.txt", 6);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Upload("a.txt", 5));
        await Upload("a.txt", 4);

        Assert.Equal(6L, error.Extensions["usedBytes"]);
        Assert.Equal([1, 2], _objects.Items.Single().Versions.Select(v => v.Number));
    }

    [Fact]
    public async Task Deleting_a_version_or_an_object_frees_space_for_the_next_upload()
    {
        var first = (await Upload("a.txt", 6)).Object;
        await Upload("a.txt", 4);
        await Assert.ThrowsAsync<ConflictException>(() => Upload("b.txt", 1));

        await _service.DeleteAsync(_bucket.Id, "a.txt", first.VersionId, Ct);
        await Upload("b.txt", 6);
        await _service.DeleteAsync(_bucket.Id, "a.txt", versionId: null, Ct);
        await Upload("c.txt", 4);

        Assert.Equal(["b.txt", "c.txt"], _objects.Items.Select(o => o.Key).Order());
    }

    [Fact]
    public async Task Bucket_without_quota_accepts_any_upload()
    {
        _bucket.QuotaBytes = null;

        await Upload("a.txt", 1000);

        Assert.Single(_files.Files);
    }

    private Task<UploadResult> Upload(string key, int size) =>
        _service.UploadAsync(_bucket.Id, key, new UploadContent(new MemoryStream(new byte[size]), size, "text/plain"), Ct);
}
