namespace ObjectStorage.Services.Objects;

/// <summary>Metadata of an object in a bucket.</summary>
/// <param name="Id">Object id.</param>
/// <param name="Key">Object key, unique within the bucket; may contain '/' as a folder separator.</param>
/// <param name="Size">Content size in bytes.</param>
/// <param name="ContentType">MIME type given at upload.</param>
/// <param name="CreatedAt">When the key was first uploaded.</param>
/// <param name="UpdatedAt">When the content was last replaced.</param>
public record ObjectResponse(Guid Id, string Key, long Size, string ContentType, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>Uploaded content: the stream, its declared length and MIME type.</summary>
public record UploadContent(Stream Stream, long Length, string? ContentType);

/// <summary>Upload outcome: <paramref name="Created"/> is false when an existing key was replaced.</summary>
public record UploadResult(ObjectResponse Object, bool Created);

/// <summary>Object content opened for reading; the caller disposes <paramref name="Content"/>.</summary>
public record ObjectDownload(Stream Content, string ContentType, long Size);
