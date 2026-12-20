using Microsoft.Extensions.Logging;
using ObjectStorage.Repositories;
using ObjectStorage.Repositories.Entities;
using ObjectStorage.Repositories.Files;
using ObjectStorage.Services.Errors;

namespace ObjectStorage.Services.Objects;

/// <summary>
/// Objects and their versions: content on disk, metadata in the database. Every upload adds a version;
/// the latest one (highest number) is the current content. A file is written before its metadata, and a
/// file the metadata no longer points to is deleted, so a failure leaves no orphan file and no row
/// without content.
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
        return all.Select(o => ToResponse(o, Latest(o))).ToList();
    }

    public async Task<UploadResult> UploadAsync(Guid bucketId, string key, UploadContent content, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        if (content.Length <= 0)
        {
            throw new ValidationException("file", "File is empty.");
        }

        var bucket = await EnsureBucketExistsAsync(bucketId, cancellationToken);
        await EnsureQuotaAllowsAsync(bucket, content.Length, cancellationToken);

        var existing = await objects.GetByKeyAsync(bucketId, key, cancellationToken);
        var saved = await files.SaveAsync(bucketId, content.Stream, cancellationToken);
        var now = clock.GetUtcNow();
        var version = new ObjectVersion
        {
            Id = Guid.NewGuid(),
            Size = saved.Size,
            ContentType = string.IsNullOrWhiteSpace(content.ContentType) ? DefaultContentType : content.ContentType,
            StoragePath = saved.Path,
            CreatedAt = now,
        };

        try
        {
            if (existing is null)
            {
                var created = new StoredObject { Id = Guid.NewGuid(), BucketId = bucketId, Key = key, CreatedAt = now };
                version.ObjectId = created.Id;
                version.Number = 1;
                created.Versions.Add(version);
                await objects.AddAsync(created, cancellationToken);
                return new UploadResult(ToResponse(created, version), Created: true);
            }

            // One above the highest, not count + 1: after deleting version 1 of [1, 2] the next one is 3.
            version.ObjectId = existing.Id;
            version.Number = existing.Versions.Max(v => v.Number) + 1;
            await objects.AddVersionAsync(version, cancellationToken);
            return new UploadResult(ToResponse(existing, version), Created: false);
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

    public async Task<IReadOnlyList<VersionResponse>> ListVersionsAsync(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        var stored = await GetExistingAsync(bucketId, key, cancellationToken);
        var latest = Latest(stored);
        return stored.Versions
            .OrderByDescending(v => v.Number)
            .Select(v => new VersionResponse(v.Id, v.Number, v.Size, v.ContentType, v.CreatedAt, IsLatest: v == latest))
            .ToList();
    }

    public async Task<ObjectDownload> DownloadAsync(Guid bucketId, string key, Guid? versionId, CancellationToken cancellationToken)
    {
        var stored = await GetExistingAsync(bucketId, key, cancellationToken);
        var version = versionId is { } id ? FindVersion(stored, id) : Latest(stored);
        return new ObjectDownload(files.OpenRead(version.StoragePath), version.ContentType, version.Size, version.Id);
    }

    public async Task DeleteAsync(Guid bucketId, string key, Guid? versionId, CancellationToken cancellationToken)
    {
        var stored = await GetExistingAsync(bucketId, key, cancellationToken);
        if (versionId is not { } id)
        {
            await DeleteObjectAsync(stored, cancellationToken);
            return;
        }

        var version = FindVersion(stored, id);
        if (stored.Versions.Count == 1)
        {
            await DeleteObjectAsync(stored, cancellationToken);
            return;
        }

        // The previous version becomes current by itself: it now has the highest number.
        await objects.DeleteVersionAsync(version, cancellationToken);
        await DeleteFileQuietlyAsync(version.StoragePath);
    }

    private async Task DeleteObjectAsync(StoredObject stored, CancellationToken cancellationToken)
    {
        var paths = stored.Versions.Select(v => v.StoragePath).ToList();
        await objects.DeleteAsync(stored, cancellationToken);
        foreach (var path in paths)
        {
            await DeleteFileQuietlyAsync(path);
        }
    }

    private async Task<StoredObject> GetExistingAsync(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        await EnsureBucketExistsAsync(bucketId, cancellationToken);
        return await objects.GetByKeyAsync(bucketId, key, cancellationToken)
            ?? throw new NotFoundException($"Object '{key}' was not found in bucket '{bucketId}'.");
    }

    private static ObjectVersion FindVersion(StoredObject stored, Guid versionId) =>
        stored.Versions.FirstOrDefault(v => v.Id == versionId)
        ?? throw new NotFoundException($"Version '{versionId}' of object '{stored.Key}' was not found.");

    private static ObjectVersion Latest(StoredObject stored) => stored.Versions.MaxBy(v => v.Number)
        ?? throw new InvalidOperationException($"Object '{stored.Id}' has no versions.");

    private async Task<Bucket> EnsureBucketExistsAsync(Guid bucketId, CancellationToken cancellationToken) =>
        await buckets.GetByIdAsync(bucketId, cancellationToken)
        ?? throw new NotFoundException($"Bucket '{bucketId}' was not found.");

    // Checked before the file is written, so content that would be rejected never reaches the disk.
    // Every version counts: a new version adds to the space, it does not replace the old one.
    // Two concurrent uploads can both pass the check; the quota is a limit, not a reservation.
    private async Task EnsureQuotaAllowsAsync(Bucket bucket, long size, CancellationToken cancellationToken)
    {
        if (bucket.QuotaBytes is not { } quota)
        {
            return;
        }

        var used = await objects.GetUsedBytesAsync(bucket.Id, cancellationToken);
        var remaining = Math.Max(quota - used, 0);
        if (size > remaining)
        {
            throw new ConflictException(
                $"Uploading {size} bytes would exceed the quota of bucket '{bucket.Name}': {used} of {quota} bytes used, {remaining} left.",
                new Dictionary<string, object?>
                {
                    ["quotaBytes"] = quota,
                    ["usedBytes"] = used,
                    ["remainingBytes"] = remaining,
                    ["attemptedBytes"] = size,
                });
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

    private static ObjectResponse ToResponse(StoredObject stored, ObjectVersion latest) =>
        new(stored.Id, stored.Key, latest.Id, latest.Size, latest.ContentType, stored.CreatedAt, latest.CreatedAt);
}
