using Microsoft.AspNetCore.Mvc;
using ObjectStorage.Services.Objects;

namespace ObjectStorage.Api.Controllers;

/// <summary>Objects of a bucket: files addressed by key.</summary>
/// <remarks>
/// A key may contain '/' (<c>photos/2026/cat.jpg</c>). Send it as is in the path; Swagger UI encodes
/// '/' as %2F, which is accepted too.
/// </remarks>
[ApiController]
[Route("api/buckets/{bucketId:guid}/objects")]
[Produces("application/json")]
public class ObjectsController(IObjectService objects) : ControllerBase
{
    /// <summary>Lists the objects of a bucket, ordered by key.</summary>
    /// <response code="200">Object metadata.</response>
    /// <response code="404">No bucket with this id.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ObjectResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<ObjectResponse>> List(Guid bucketId, CancellationToken cancellationToken) =>
        objects.ListAsync(bucketId, cancellationToken);

    /// <summary>Uploads a file under the key, replacing the content the key had.</summary>
    /// <param name="bucketId">Bucket id.</param>
    /// <param name="key">Object key, up to 1024 characters; '/' separates folders.</param>
    /// <param name="file">The content, as the multipart field <c>file</c>.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="201">A new object was created.</response>
    /// <response code="200">The key existed; its content was replaced.</response>
    /// <response code="400">Invalid key or empty file.</response>
    /// <response code="404">No bucket with this id.</response>
    /// <response code="409">The same key is being uploaded concurrently.</response>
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

    /// <summary>Downloads the content of an object.</summary>
    /// <response code="200">The file, with the content type given at upload.</response>
    /// <response code="400">Invalid key.</response>
    /// <response code="404">No bucket with this id, or no object with this key.</response>
    [HttpGet("{**key}")]
    [Produces("application/octet-stream")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Download(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        key = NormalizeKey(key);
        var download = await objects.DownloadAsync(bucketId, key, cancellationToken);
        return File(download.Content, download.ContentType, fileDownloadName: key[(key.LastIndexOf('/') + 1)..]);
    }

    /// <summary>Deletes an object and its file.</summary>
    /// <response code="204">Deleted.</response>
    /// <response code="400">Invalid key.</response>
    /// <response code="404">No bucket with this id, or no object with this key.</response>
    [HttpDelete("{**key}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid bucketId, string key, CancellationToken cancellationToken)
    {
        await objects.DeleteAsync(bucketId, NormalizeKey(key), cancellationToken);
        return NoContent();
    }

    // The server decodes every escape in the path except %2F, which Swagger UI sends for '/'.
    private static string NormalizeKey(string? key) =>
        (key ?? string.Empty).Replace("%2F", "/", StringComparison.OrdinalIgnoreCase);
}
