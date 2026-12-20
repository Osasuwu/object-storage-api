using Microsoft.AspNetCore.Mvc;
using ObjectStorage.Services.Objects;

namespace ObjectStorage.Api.Controllers;

/// <summary>Objects of a bucket: files addressed by key, each upload kept as a version.</summary>
/// <remarks>
/// A key may contain '/' (<c>photos/2026/cat.jpg</c>). Send it as is in the path; Swagger UI encodes
/// '/' as %2F, which is accepted too.
/// </remarks>
[ApiController]
[Route("api/buckets/{bucketId:guid}/objects")]
[Produces("application/json")]
public class ObjectsController(IObjectService objects) : ControllerBase
{
    /// <summary>Name of the response header that carries the id of the downloaded version.</summary>
    public const string VersionIdHeader = "X-Version-Id";

    /// <summary>Lists the objects of a bucket, ordered by key, each as of its latest version.</summary>
    /// <response code="200">Object metadata.</response>
    /// <response code="404">No bucket with this id.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ObjectResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<ObjectResponse>> List(Guid bucketId, CancellationToken cancellationToken) =>
        objects.ListAsync(bucketId, cancellationToken);

    /// <summary>Uploads a file under the key as its new latest version; earlier versions are kept.</summary>
    /// <param name="bucketId">Bucket id.</param>
    /// <param name="key">Object key, up to 1024 characters; '/' separates folders.</param>
    /// <param name="file">The content, as the multipart field <c>file</c>.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="201">A new object was created with its first version.</response>
    /// <response code="200">The key existed; a new version was added.</response>
    /// <response code="400">Invalid key or empty file.</response>
    /// <response code="404">No bucket with this id.</response>
    /// <response code="409">The upload would exceed the bucket quota (the body has quotaBytes, usedBytes, remainingBytes and attemptedBytes), or the same key is being uploaded concurrently.</response>
    [HttpPut("{**key}")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ObjectResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ObjectResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Upload(Guid bucketId, string key, IFormFile file, CancellationToken cancellationToken)
    {
        key = NormalizeKey(key);
        await using var stream = file.OpenReadStream();
        var result = await objects.UploadAsync(
            bucketId, key, new UploadContent(stream, file.Length, file.ContentType), cancellationToken);

        return result.Created
            ? CreatedAtAction(nameof(Download), new { bucketId, key }, result.Object)
            : Ok(result.Object);
    }

    /// <summary>Downloads the latest version of an object, or the version given by <c>versionId</c>.</summary>
    /// <param name="bucketId">Bucket id.</param>
    /// <param name="key">Object key.</param>
    /// <param name="versionId">Version to download; the latest one when omitted.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">The file, with the content type given at upload; the version id is in the X-Version-Id header.</response>
    /// <response code="400">Invalid key.</response>
    /// <response code="404">No bucket with this id, no object with this key, or no such version.</response>
    [HttpGet("{**key}")]
    [Produces("application/octet-stream")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Download(
        Guid bucketId, string key, [FromQuery] Guid? versionId, CancellationToken cancellationToken)
    {
        key = NormalizeKey(key);
        var download = await objects.DownloadAsync(bucketId, key, versionId, cancellationToken);
        Response.Headers[VersionIdHeader] = download.VersionId.ToString();
        return File(download.Content, download.ContentType, fileDownloadName: key[(key.LastIndexOf('/') + 1)..]);
    }

    /// <summary>Deletes one version of an object, or the whole object with all its versions.</summary>
    /// <remarks>
    /// With <c>versionId</c> only that version and its file are deleted; if it was the latest, the previous
    /// one becomes current, and if it was the only one, the object is deleted. Without <c>versionId</c>
    /// the object and every version are deleted.
    /// </remarks>
    /// <param name="bucketId">Bucket id.</param>
    /// <param name="key">Object key.</param>
    /// <param name="versionId">Version to delete; the whole object when omitted.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Deleted.</response>
    /// <response code="400">Invalid key.</response>
    /// <response code="404">No bucket with this id, no object with this key, or no such version.</response>
    [HttpDelete("{**key}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(
        Guid bucketId, string key, [FromQuery] Guid? versionId, CancellationToken cancellationToken)
    {
        await objects.DeleteAsync(bucketId, NormalizeKey(key), versionId, cancellationToken);
        return NoContent();
    }

    /// <summary>Lists the versions of an object, newest first.</summary>
    /// <param name="bucketId">Bucket id.</param>
    /// <param name="key">Object key.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="200">Versions; the first one is the latest.</response>
    /// <response code="400">Invalid key.</response>
    /// <response code="404">No bucket with this id, or no object with this key.</response>
    [HttpGet("~/api/buckets/{bucketId:guid}/versions/{**key}")]
    [ProducesResponseType<IReadOnlyList<VersionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<VersionResponse>> ListVersions(Guid bucketId, string key, CancellationToken cancellationToken) =>
        objects.ListVersionsAsync(bucketId, NormalizeKey(key), cancellationToken);

    // The server decodes every escape in the path except %2F, which Swagger UI sends for '/'.
    private static string NormalizeKey(string? key) =>
        (key ?? string.Empty).Replace("%2F", "/", StringComparison.OrdinalIgnoreCase);
}
