namespace ObjectStorage.Services.Objects;

/// <summary>Metadata of an object in a bucket, as of its latest version.</summary>
/// <param name="Id">Object id.</param>
/// <param name="Key">Object key, unique within the bucket; may contain '/' as a folder separator.</param>
/// <param name="VersionId">Id of the latest version, the one a download without a version returns.</param>
/// <param name="Size">Size of the latest version in bytes.</param>
/// <param name="ContentType">MIME type of the latest version.</param>
/// <param name="CreatedAt">When the key was first uploaded.</param>
/// <param name="UpdatedAt">When the latest version was uploaded.</param>
public record ObjectResponse(
    Guid Id, string Key, Guid VersionId, long Size, string ContentType, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>One version of an object.</summary>
/// <param name="Id">Version id, used as <c>versionId</c> to download or delete this version.</param>
/// <param name="Number">Sequence number within the object, starting at 1; the latest version has the highest number.</param>
/// <param name="Size">Content size in bytes.</param>
/// <param name="ContentType">MIME type given at upload.</param>
/// <param name="CreatedAt">When this version was uploaded.</param>
/// <param name="IsLatest">Whether this is the current version of the object.</param>
public record VersionResponse(Guid Id, int Number, long Size, string ContentType, DateTimeOffset CreatedAt, bool IsLatest);

/// <summary>Uploaded content: the stream, its declared length and MIME type.</summary>
public record UploadContent(Stream Stream, long Length, string? ContentType);

/// <summary>Upload outcome: <paramref name="Created"/> is false when a new version was added to an existing key.</summary>
public record UploadResult(ObjectResponse Object, bool Created);

/// <summary>Content of one version opened for reading; the caller disposes <paramref name="Content"/>.</summary>
public record ObjectDownload(Stream Content, string ContentType, long Size, Guid VersionId);
