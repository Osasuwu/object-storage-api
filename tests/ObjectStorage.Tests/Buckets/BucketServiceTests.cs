using ObjectStorage.Repositories.Entities;
using ObjectStorage.Services.Buckets;
using ObjectStorage.Services.Errors;
using ObjectStorage.Tests.Fakes;

namespace ObjectStorage.Tests.Buckets;

public class BucketServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly InMemoryBucketRepository _repository = new();
    private readonly FixedTimeProvider _clock = new(T0);
    private readonly BucketService _service;

    public BucketServiceTests() => _service = new BucketService(_repository, _clock);

    [Fact]
    public async Task Create_with_valid_name_stores_bucket_and_returns_it()
    {
        var created = await _service.CreateAsync(new CreateBucketRequest("photos"), Ct);

        Assert.Equal("photos", created.Name);
        Assert.Equal(T0, created.CreatedAt);
        Assert.Equal(T0, created.UpdatedAt);
        var stored = Assert.Single(_repository.Items);
        Assert.Equal(created.Id, stored.Id);
        Assert.NotEqual(Guid.Empty, stored.Id);
    }

    // Boundaries of the naming rule: 3 and 63 characters are the shortest and longest allowed.
    [Theory]
    [InlineData("abc")]
    [InlineData("my-bucket-01")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 63
    public async Task Create_accepts_names_within_the_rules(string name)
    {
        var created = await _service.CreateAsync(new CreateBucketRequest(name), Ct);

        Assert.Equal(name, created.Name);
    }

    [Theory]
    [InlineData("", "Bucket name is required.")]
    [InlineData("ab", "Bucket name must be between 3 and 63 characters long.")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Bucket name must be between 3 and 63 characters long.")] // 64
    [InlineData("Photos", BadCharacters)]
    [InlineData("my_bucket", BadCharacters)]
    [InlineData("-photos", BadCharacters)]
    [InlineData("photos-", BadCharacters)]
    public async Task Create_with_invalid_name_fails_validation_and_stores_nothing(string name, string expectedMessage)
    {
        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateAsync(new CreateBucketRequest(name), Ct));

        Assert.Equal([expectedMessage], error.Errors["name"]);
        Assert.Empty(_repository.Items);
    }

    [Fact]
    public async Task Create_with_taken_name_fails_validation()
    {
        await _service.CreateAsync(new CreateBucketRequest("photos"), Ct);

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateAsync(new CreateBucketRequest("photos"), Ct));

        Assert.Equal(["A bucket named 'photos' already exists."], error.Errors["name"]);
        Assert.Single(_repository.Items);
    }

    [Fact]
    public async Task Create_that_loses_a_race_on_the_unique_index_fails_validation()
    {
        _repository.FailNextWriteWithDuplicate = true;

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.CreateAsync(new CreateBucketRequest("photos"), Ct));

        Assert.Equal(["A bucket named 'photos' already exists."], error.Errors["name"]);
    }

    [Fact]
    public async Task Get_missing_bucket_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(Guid.NewGuid(), Ct));
    }

    [Fact]
    public async Task Update_renames_bucket_and_moves_updated_at_only()
    {
        var bucket = Seed("photos");
        _clock.Now = T0.AddHours(1);

        var updated = await _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("pictures"), Ct);

        Assert.Equal("pictures", updated.Name);
        Assert.Equal(T0, updated.CreatedAt);
        Assert.Equal(T0.AddHours(1), updated.UpdatedAt);
        Assert.Equal("pictures", bucket.Name);
    }

    [Fact]
    public async Task Update_keeping_its_own_name_is_not_a_conflict()
    {
        var bucket = Seed("photos");

        var updated = await _service.UpdateAsync(bucket.Id, new UpdateBucketRequest("photos"), Ct);

        Assert.Equal("photos", updated.Name);
    }

    [Fact]
    public async Task Update_to_name_of_another_bucket_fails_validation_and_keeps_old_name()
    {
        Seed("photos");
        var other = Seed("videos");

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => _service.UpdateAsync(other.Id, new UpdateBucketRequest("photos"), Ct));

        Assert.Equal(["A bucket named 'photos' already exists."], error.Errors["name"]);
        Assert.Equal("videos", other.Name);
    }

    [Fact]
    public async Task Update_missing_bucket_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.UpdateAsync(Guid.NewGuid(), new UpdateBucketRequest("photos"), Ct));
    }

    [Fact]
    public async Task Delete_removes_the_bucket()
    {
        var keep = Seed("keep");
        var bucket = Seed("photos");

        await _service.DeleteAsync(bucket.Id, Ct);

        Assert.Equal([keep.Id], _repository.Items.Select(b => b.Id));
    }

    [Fact]
    public async Task Delete_missing_bucket_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(Guid.NewGuid(), Ct));
    }

    private const string BadCharacters =
        "Bucket name may contain only lowercase Latin letters, digits and hyphens, and must start and end with a letter or digit.";

    private Bucket Seed(string name)
    {
        var bucket = new Bucket { Id = Guid.NewGuid(), Name = name, CreatedAt = T0, UpdatedAt = T0 };
        _repository.Items.Add(bucket);
        return bucket;
    }
}
