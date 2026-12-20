namespace ObjectStorage.Services.Objects;

public interface IObjectService
{
    Task<IReadOnlyList<ObjectResponse>> ListAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <summary>Stores the content as a new version of the key; the key is created on its first upload.</summary>
    Task<UploadResult> UploadAsync(Guid bucketId, string key, UploadContent content, CancellationToken cancellationToken);

    /// <summary>Versions of the object, newest first.</summary>
    Task<IReadOnlyList<VersionResponse>> ListVersionsAsync(Guid bucketId, string key, CancellationToken cancellationToken);

    /// <summary>Opens the given version, or the latest one when <paramref name="versionId"/> is null.</summary>
    Task<ObjectDownload> DownloadAsync(Guid bucketId, string key, Guid? versionId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the given version, or the whole object with all its versions when <paramref name="versionId"/>
    /// is null. Deleting the only remaining version deletes the object.
    /// </summary>
    Task DeleteAsync(Guid bucketId, string key, Guid? versionId, CancellationToken cancellationToken);
}
