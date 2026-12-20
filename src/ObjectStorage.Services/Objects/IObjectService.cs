namespace ObjectStorage.Services.Objects;

public interface IObjectService
{
    Task<IReadOnlyList<ObjectResponse>> ListAsync(Guid bucketId, CancellationToken cancellationToken);

    /// <summary>Stores the content under the key, replacing the existing content of the key.</summary>
    Task<UploadResult> UploadAsync(Guid bucketId, string key, UploadContent content, CancellationToken cancellationToken);

    Task<ObjectDownload> DownloadAsync(Guid bucketId, string key, CancellationToken cancellationToken);

    Task DeleteAsync(Guid bucketId, string key, CancellationToken cancellationToken);
}
