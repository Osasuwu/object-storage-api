using Microsoft.Extensions.Logging.Abstractions;
using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Services.Errors;
using ObjectStorage.Services.Objects;
using ObjectStorage.Tests.Fakes;

namespace ObjectStorage.Tests.Objects;

public class ObjectServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly InMemoryBucketRepository _buckets = new();
    private readonly InMemoryObjectRepository _objects = new();
    private readonly InMemoryFileStorage _files = new();
    private readonly FixedTimeProvider _clock = new(T0);
    private readonly ObjectService _service;
    private readonly Bucket _bucket;

    public ObjectServiceTests()
    {
        _service = new ObjectService(_buckets, _objects, _files, _clock, NullLogger<ObjectService>.Instance);
        _bucket = new Bucket { Id = Guid.NewGuid(), Name = "photos", CreatedAt = T0, UpdatedAt = T0 };
        _buckets.Items.Add(_bucket);
    }

    [Fact]
    public async Task Upload_of_new_key_stores_file_and_metadata()
    {
        var result = await _service.UploadAsync(_bucket.Id, "2026/cat.jpg", Content("meow", "image/jpeg"), Ct);

        Assert.True(result.Created);
        Assert.Equal("2026/cat.jpg", result.Object.Key);
        Assert.Equal(4, result.Object.Size);
        Assert.Equal("image/jpeg", result.Object.ContentType);
        var stored = Assert.Single(_objects.Items);
        Assert.Equal("meow"u8.ToArray(), _files.Files[stored.StoragePath]);
    }

    [Fact]
    public async Task Upload_without_content_type_defaults_to_octet_stream()
    {
        var result = await _service.UploadAsync(_bucket.Id, "blob", Content("x", contentType: null), Ct);

        Assert.Equal("application/octet-stream", result.Object.ContentType);
    }

    [Fact]
    public async Task Upload_to_existing_key_replaces_content_and_deletes_old_file()
    {
        await _service.UploadAsync(_bucket.Id, "a.txt", Content("old"), Ct);
        var oldPath = _objects.Items.Single().StoragePath;
        _clock.Now = T0.AddMinutes(5);

        var result = await _service.UploadAsync(_bucket.Id, "a.txt", Content("newer"), Ct);

        Assert.False(result.Created);
        Assert.Equal(5, result.Object.Size);
        Assert.Equal(T0, result.Object.CreatedAt);
        Assert.Equal(T0.AddMinutes(5), result.Object.UpdatedAt);
        var stored = Assert.Single(_objects.Items);
        Assert.Equal([stored.StoragePath], _files.Files.Keys);
        Assert.NotEqual(oldPath, stored.StoragePath);
    }

    [Fact]
    public async Task Upload_of_empty_file_is_rejected_before_anything_is_written()
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.UploadAsync(_bucket.Id, "a.txt", Content(""), Ct));

        Assert.Equal(["File is empty."], error.Errors["file"]);
        Assert.Empty(_files.Files);
        Assert.Empty(_objects.Items);
    }

    [Theory]
    [InlineData("", "Object key is required.")]
    [InlineData("/a.txt", "Object key must not start or end with '/' or contain empty segments.")]
    [InlineData("dir/", "Object key must not start or end with '/' or contain empty segments.")]
    [InlineData("a//b", "Object key must not start or end with '/' or contain empty segments.")]
    [InlineData("a\nb", "Object key must not contain control characters.")]
    public async Task Upload_with_invalid_key_is_rejected(string key, string message)
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.UploadAsync(_bucket.Id, key, Content("x"), Ct));

        Assert.Equal([message], error.Errors["key"]);
        Assert.Empty(_files.Files);
    }

    [Fact]
    public async Task Key_of_max_length_is_accepted_and_one_more_character_is_rejected()
    {
        await _service.UploadAsync(_bucket.Id, new string('k', 1024), Content("x"), Ct);

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.UploadAsync(_bucket.Id, new string('k', 1025), Content("x"), Ct));
        Assert.Equal(["Object key must be at most 1024 characters long."], error.Errors["key"]);
    }

    [Fact]
    public async Task Upload_to_missing_bucket_throws_not_found_and_writes_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.UploadAsync(Guid.NewGuid(), "a.txt", Content("x"), Ct));

        Assert.Empty(_files.Files);
    }

    [Fact]
    public async Task Failed_metadata_write_removes_the_saved_file()
    {
        _objects.FailNextWrite = new InvalidOperationException("database is down");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UploadAsync(_bucket.Id, "a.txt", Content("x"), Ct));

        Assert.Empty(_files.Files);
        Assert.Empty(_objects.Items);
    }

    [Fact]
    public async Task Failed_replace_keeps_the_old_file_and_removes_the_new_one()
    {
        await _service.UploadAsync(_bucket.Id, "a.txt", Content("old"), Ct);
        var oldPath = _objects.Items.Single().StoragePath;
        _objects.FailNextWrite = new InvalidOperationException("database is down");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UploadAsync(_bucket.Id, "a.txt", Content("new"), Ct));

        Assert.Equal([oldPath], _files.Files.Keys);
    }

    [Fact]
    public async Task Concurrent_upload_of_same_key_throws_conflict_and_removes_the_saved_file()
    {
        _objects.FailNextWrite = new DuplicateKeyException("duplicate", new Exception());

        await Assert.ThrowsAsync<ConflictException>(
            () => _service.UploadAsync(_bucket.Id, "a.txt", Content("x"), Ct));

        Assert.Empty(_files.Files);
    }

    [Fact]
    public async Task Download_returns_the_stored_content()
    {
        await _service.UploadAsync(_bucket.Id, "a.txt", Content("hello", "text/plain"), Ct);

        var download = await _service.DownloadAsync(_bucket.Id, "a.txt", Ct);

        using var reader = new StreamReader(download.Content);
        Assert.Equal("hello", await reader.ReadToEndAsync());
        Assert.Equal("text/plain", download.ContentType);
        Assert.Equal(5, download.Size);
    }

    [Fact]
    public async Task Download_of_missing_key_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DownloadAsync(_bucket.Id, "nope.txt", Ct));
    }

    [Fact]
    public async Task Delete_removes_metadata_and_file()
    {
        await _service.UploadAsync(_bucket.Id, "a.txt", Content("x"), Ct);
        await _service.UploadAsync(_bucket.Id, "b.txt", Content("y"), Ct);

        await _service.DeleteAsync(_bucket.Id, "a.txt", Ct);

        var left = Assert.Single(_objects.Items);
        Assert.Equal("b.txt", left.Key);
        Assert.Equal([left.StoragePath], _files.Files.Keys);
    }

    [Fact]
    public async Task List_returns_only_objects_of_the_bucket_ordered_by_key()
    {
        var other = new Bucket { Id = Guid.NewGuid(), Name = "other", CreatedAt = T0, UpdatedAt = T0 };
        _buckets.Items.Add(other);
        await _service.UploadAsync(_bucket.Id, "b.txt", Content("x"), Ct);
        await _service.UploadAsync(_bucket.Id, "a.txt", Content("x"), Ct);
        await _service.UploadAsync(other.Id, "c.txt", Content("x"), Ct);

        var list = await _service.ListAsync(_bucket.Id, Ct);

        Assert.Equal(["a.txt", "b.txt"], list.Select(o => o.Key));
    }

    private static UploadContent Content(string text, string? contentType = "text/plain")
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return new UploadContent(new MemoryStream(bytes), bytes.Length, contentType);
    }
}
