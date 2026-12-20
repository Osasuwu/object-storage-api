using Microsoft.Extensions.Logging;
using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Repositories.Files;
using ObjectStorage.Services.Errors;

namespace ObjectStorage.Services.Objects;

/// <summary>
/// Objects: content on disk, metadata in the database. The file is written before its metadata,
/// and a file the metadata no longer points to is deleted, so a failure leaves no orphan file
/// and no row without content.
/// </summary>
public class ObjectService(
    IBucketRepository buckets,
    IObjectRepository objects,
    IFileStorage files,
    TimeProvider clock,
    ILogger<ObjectService> logger) : IObjectService
{
    private const string DefaultContentType = "application/octet-stream";

    public async Task<IReadOnlyList<ObjectResponse>> ListAsync(Guid bucketId, CancellationToken cancellationToken)
    {
        await EnsureBucketExistsAsync(bucketId, cancellationToken);
        var all = await objects.ListAsync(bucketId, cancellationToken);
        return all.Select(ToResponse).ToList();
    }

    public async Task<UploadResult> UploadAsync(Guid bucketId, string key, UploadContent content, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        if (content.Length <= 0)
        {
            throw new ValidationException("file", "File is empty.");
        }

        await EnsureBucketExistsAsync(bucketId, cancellationToken);

        var existing = await objects.GetByKeyAsync(bucketId, key, cancellationToken);
        var saved = await files.SaveAsync(bucketId, content.Stream, cancellationToken);
        var contentType = string.IsNullOrWhiteSpace(content.ContentType) ? DefaultContentType : content.ContentType;
        var now = clock.GetUtcNow();

        try
        {
            if (existing is null)
            {
                var created = new StoredObject
                {
                    Id = Guid.NewGuid(),
                    BucketId = bucketId,
                    Key = key,
                    Size = saved.Size,
                    ContentType = contentType,
                    StoragePath = saved.Path,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                await objects.AddAsync(created, cancellationToken);
                return new UploadResult(ToResponse(created), Created: true);
            }

            var oldPath = existing.StoragePath;
            existing.Size = saved.Size;
            existing.ContentType = contentType;
            existing.StoragePath = saved.Path;
            existing.UpdatedAt = now;
            await objects.UpdateAsync(existing, cancellationToken);
            await DeleteFileQuietlyAsync(oldPath);
            return new UploadResult(ToResponse(existing), Created: false);
        }
        catch (DuplicateKeyException)
        {
            await DeleteFileQuietlyAsync(saved.Path);
            throw new ConflictException($"Object '{key}' is being uploaded concurrently; retry the request.");
        }
        catch
        {
            await DeleteFileQuietlyAsync(saved.Path);
            throw;
        }
    }

    public async Task<ObjectDownload> DownloadAsync(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        var stored = await GetExistingAsync(bucketId, key, cancellationToken);
        return new ObjectDownload(files.OpenRead(stored.StoragePath), stored.ContentType, stored.Size);
    }

    public async Task DeleteAsync(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        var stored = await GetExistingAsync(bucketId, key, cancellationToken);
        await objects.DeleteAsync(stored, cancellationToken);
        await DeleteFileQuietlyAsync(stored.StoragePath);
    }

    private async Task<StoredObject> GetExistingAsync(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        await EnsureBucketExistsAsync(bucketId, cancellationToken);
        return await objects.GetByKeyAsync(bucketId, key, cancellationToken)
            ?? throw new NotFoundException($"Object '{key}' was not found in bucket '{bucketId}'.");
    }

    private async Task EnsureBucketExistsAsync(Guid bucketId, CancellationToken cancellationToken)
    {
        if (await buckets.GetByIdAsync(bucketId, cancellationToken) is null)
        {
            throw new NotFoundException($"Bucket '{bucketId}' was not found.");
        }
    }

    private static void ValidateKey(string key)
    {
        if (ObjectKeyRules.Validate(key) is { } error)
        {
            throw new ValidationException("key", error);
        }
    }

    // The metadata is already consistent; a file left behind wastes space but breaks nothing.
    private async Task DeleteFileQuietlyAsync(string path)
    {
        try
        {
            await files.DeleteAsync(path, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not delete stored file {Path}", path);
        }
    }

    private static ObjectResponse ToResponse(StoredObject stored) =>
        new(stored.Id, stored.Key, stored.Size, stored.ContentType, stored.CreatedAt, stored.UpdatedAt);
}
