using Microsoft.Extensions.Logging.Abstractions;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Services.Errors;
using ObjectStorage.Services.Objects;
using ObjectStorage.Tests.Fakes;

namespace ObjectStorage.Tests.Objects;

public class ObjectVersionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly InMemoryBucketRepository _buckets = new();
    private readonly InMemoryObjectRepository _objects = new();
    private readonly InMemoryFileStorage _files = new();
    private readonly FixedTimeProvider _clock = new(T0);
    private readonly ObjectService _service;
    private readonly Bucket _bucket;

    public ObjectVersionTests()
    {
        _service = new ObjectService(_buckets, _objects, _files, _clock, NullLogger<ObjectService>.Instance);
        _bucket = new Bucket { Id = Guid.NewGuid(), Name = "docs", CreatedAt = T0, UpdatedAt = T0 };
        _buckets.Items.Add(_bucket);
    }

    [Fact]
    public async Task Upload_to_existing_key_adds_a_version_and_keeps_the_old_file()
    {
        var first = await Upload("old");
        _clock.Now = T0.AddMinutes(5);

        var second = await _service.UploadAsync(_bucket.Id, "a.txt", Content("newer"), Ct);

        Assert.False(second.Created);
        Assert.Equal(first.Id, second.Object.Id);
        Assert.NotEqual(first.VersionId, second.Object.VersionId);
        Assert.Equal(5, second.Object.Size);
        Assert.Equal(T0, second.Object.CreatedAt);
        Assert.Equal(T0.AddMinutes(5), second.Object.UpdatedAt);
        var versions = _objects.Items.Single().Versions;
        Assert.Equal([1, 2], versions.Select(v => v.Number));
        Assert.Equal(2, _files.Files.Count);
    }

    [Fact]
    public async Task Download_without_version_returns_the_latest_and_with_version_returns_that_one()
    {
        var first = await Upload("first");
        var second = await Upload("second");

        var latest = await _service.DownloadAsync(_bucket.Id, "a.txt", versionId: null, Ct);
        var old = await _service.DownloadAsync(_bucket.Id, "a.txt", first.VersionId, Ct);

        Assert.Equal(("second", second.VersionId), (await Read(latest), latest.VersionId));
        Assert.Equal(("first", first.VersionId), (await Read(old), old.VersionId));
    }

    [Fact]
    public async Task Versions_are_listed_newest_first_with_only_the_newest_marked_latest()
    {
        await Upload("a");
        _clock.Now = T0.AddMinutes(1);
        await Upload("bb");
        _clock.Now = T0.AddMinutes(2);
        await Upload("ccc");

        var versions = await _service.ListVersionsAsync(_bucket.Id, "a.txt", Ct);

        Assert.Equal([3, 2, 1], versions.Select(v => v.Number));
        Assert.Equal([3L, 2L, 1L], versions.Select(v => v.Size));
        Assert.Equal([T0.AddMinutes(2), T0.AddMinutes(1), T0], versions.Select(v => v.CreatedAt));
        Assert.Equal([true, false, false], versions.Select(v => v.IsLatest));
    }

    [Fact]
    public async Task Deleting_the_latest_version_makes_the_previous_one_current()
    {
        var first = await Upload("first");
        var second = await Upload("second");

        await _service.DeleteAsync(_bucket.Id, "a.txt", second.VersionId, Ct);

        var download = await _service.DownloadAsync(_bucket.Id, "a.txt", versionId: null, Ct);
        Assert.Equal(("first", first.VersionId), (await Read(download), download.VersionId));
        Assert.Equal([PathOf(first.VersionId)], _files.Files.Keys);
    }

    [Fact]
    public async Task Deleting_an_older_version_keeps_the_latest_and_removes_only_that_file()
    {
        var first = await Upload("first");
        var second = await Upload("second");
        var secondPath = PathOf(second.VersionId);

        await _service.DeleteAsync(_bucket.Id, "a.txt", first.VersionId, Ct);

        var listed = Assert.Single(await _service.ListAsync(_bucket.Id, Ct));
        Assert.Equal(second.VersionId, listed.VersionId);
        Assert.Equal([secondPath], _files.Files.Keys);
    }

    [Fact]
    public async Task Deleting_the_only_version_deletes_the_object()
    {
        var only = await Upload("x");

        await _service.DeleteAsync(_bucket.Id, "a.txt", only.VersionId, Ct);

        Assert.Empty(_objects.Items);
        Assert.Empty(_files.Files);
    }

    [Fact]
    public async Task New_version_after_deleting_an_older_one_is_numbered_above_the_highest()
    {
        var first = await Upload("1");
        await Upload("2");
        await _service.DeleteAsync(_bucket.Id, "a.txt", first.VersionId, Ct);

        await Upload("3");

        Assert.Equal([3, 2], (await _service.ListVersionsAsync(_bucket.Id, "a.txt", Ct)).Select(v => v.Number));
    }

    [Fact]
    public async Task Deleting_the_object_without_a_version_removes_every_version_file()
    {
        await Upload("first");
        await Upload("second");

        await _service.DeleteAsync(_bucket.Id, "a.txt", versionId: null, Ct);

        Assert.Empty(_objects.Items);
        Assert.Empty(_files.Files);
    }

    [Fact]
    public async Task Unknown_version_is_not_found_for_download_and_delete()
    {
        await Upload("x");
        var missing = Guid.NewGuid();

        var download = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.DownloadAsync(_bucket.Id, "a.txt", missing, Ct));
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(_bucket.Id, "a.txt", missing, Ct));

        Assert.Equal($"Version '{missing}' of object 'a.txt' was not found.", download.Detail);
        Assert.Single(_objects.Items.Single().Versions);
        Assert.Single(_files.Files);
    }

    private async Task<ObjectResponse> Upload(string text) =>
        (await _service.UploadAsync(_bucket.Id, "a.txt", Content(text), Ct)).Object;

    private string PathOf(Guid versionId) =>
        _objects.Items.SelectMany(o => o.Versions).Single(v => v.Id == versionId).StoragePath;

    private static async Task<string> Read(ObjectDownload download)
    {
        using var reader = new StreamReader(download.Content);
        return await reader.ReadToEndAsync();
    }

    private static UploadContent Content(string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return new UploadContent(new MemoryStream(bytes), bytes.Length, "text/plain");
    }
}
