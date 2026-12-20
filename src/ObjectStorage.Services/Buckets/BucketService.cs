using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Repositories.Files;
using ObjectStorage.Services.Errors;

namespace ObjectStorage.Services.Buckets;

public class BucketService(
    IBucketRepository buckets,
    IObjectRepository objects,
    IFileStorage files,
    TimeProvider clock) : IBucketService
{
    private const string NameField = "name";

    public async Task<IReadOnlyList<BucketResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var all = await buckets.GetAllAsync(cancellationToken);
        return all.Select(ToResponse).ToList();
    }

    public async Task<BucketResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await GetExistingAsync(id, cancellationToken));

    public async Task<BucketResponse> CreateAsync(CreateBucketRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameAvailableAsync(request.Name, excludeId: null, cancellationToken);

        var now = clock.GetUtcNow();
        var bucket = new Bucket { Id = Guid.NewGuid(), Name = request.Name, CreatedAt = now, UpdatedAt = now };

        try
        {
            await buckets.AddAsync(bucket, cancellationToken);
        }
        catch (DuplicateKeyException)
        {
            throw DuplicateName(request.Name);
        }

        return ToResponse(bucket);
    }

    public async Task<BucketResponse> UpdateAsync(Guid id, UpdateBucketRequest request, CancellationToken cancellationToken)
    {
        var bucket = await GetExistingAsync(id, cancellationToken);
        await EnsureNameAvailableAsync(request.Name, excludeId: id, cancellationToken);

        bucket.Name = request.Name;
        bucket.UpdatedAt = clock.GetUtcNow();

        try
        {
            await buckets.UpdateAsync(bucket, cancellationToken);
        }
        catch (DuplicateKeyException)
        {
            throw DuplicateName(request.Name);
        }

        return ToResponse(bucket);
    }

    public async Task DeleteAsync(Guid id, bool force, CancellationToken cancellationToken)
    {
        var bucket = await GetExistingAsync(id, cancellationToken);

        if (!force && await objects.AnyInBucketAsync(id, cancellationToken))
        {
            throw new ConflictException(
                $"Bucket '{bucket.Name}' is not empty. Delete its objects first or repeat with ?force=true.");
        }

        // Object rows go with the bucket through the FK cascade; then the bucket's files.
        await buckets.DeleteAsync(bucket, cancellationToken);
        await files.DeleteBucketAsync(id, cancellationToken);
    }

    private async Task<Bucket> GetExistingAsync(Guid id, CancellationToken cancellationToken) =>
        await buckets.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException($"Bucket '{id}' was not found.");

    private async Task EnsureNameAvailableAsync(string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (BucketNameRules.Validate(name) is { } error)
        {
            throw new ValidationException(NameField, error);
        }

        if (await buckets.NameExistsAsync(name, excludeId, cancellationToken))
        {
            throw DuplicateName(name);
        }
    }

    // Issue #1 lists a duplicate name among invalid input, so it is a 400 validation error.
    private static ValidationException DuplicateName(string name) =>
        new(NameField, $"A bucket named '{name}' already exists.");

    private static BucketResponse ToResponse(Bucket bucket) =>
        new(bucket.Id, bucket.Name, bucket.CreatedAt, bucket.UpdatedAt);
}
