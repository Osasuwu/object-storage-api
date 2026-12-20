using Microsoft.AspNetCore.Mvc;
using ObjectStorage.Services.Buckets;

namespace ObjectStorage.Api.Controllers;

/// <summary>Buckets: named containers for objects.</summary>
[ApiController]
[Route("api/buckets")]
[Produces("application/json")]
public class BucketsController(IBucketService buckets) : ControllerBase
{
    /// <summary>Lists all buckets, ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BucketResponse>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BucketResponse>> GetAll(CancellationToken cancellationToken) =>
        buckets.GetAllAsync(cancellationToken);

    /// <summary>Gets one bucket.</summary>
    /// <param name="id">Bucket id.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    [HttpGet("{id:guid}", Name = nameof(GetById))]
    [ProducesResponseType<BucketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<BucketResponse> GetById(Guid id, CancellationToken cancellationToken) =>
        buckets.GetByIdAsync(id, cancellationToken);

    /// <summary>Creates a bucket, optionally with a size quota.</summary>
    /// <response code="201">Created; the Location header points at the new bucket.</response>
    /// <response code="400">The name is empty, too short or long, has forbidden characters, or is taken; or the quota is negative.</response>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<BucketResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<BucketResponse>> Create(CreateBucketRequest request, CancellationToken cancellationToken)
    {
        var created = await buckets.CreateAsync(request, cancellationToken);
        return CreatedAtRoute(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Renames a bucket and sets or removes its quota.</summary>
    /// <remarks>Both fields are replaced: a request without <c>quotaBytes</c> removes the quota.</remarks>
    /// <response code="200">The updated bucket.</response>
    /// <response code="400">The new name is invalid or taken, or the quota is negative.</response>
    /// <response code="404">No bucket with this id.</response>
    /// <response code="409">The new quota is below the space the bucket already uses; the body has quotaBytes and usedBytes.</response>
    [HttpPut("{id:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType<BucketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<BucketResponse> Update(Guid id, UpdateBucketRequest request, CancellationToken cancellationToken) =>
        buckets.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a bucket.</summary>
    /// <param name="id">Bucket id.</param>
    /// <param name="force">Also delete the bucket's objects and their files; without it a non-empty bucket is kept.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="204">Deleted.</response>
    /// <response code="404">No bucket with this id.</response>
    /// <response code="409">The bucket has objects and <c>force</c> is not set.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] bool force, CancellationToken cancellationToken)
    {
        await buckets.DeleteAsync(id, force, cancellationToken);
        return NoContent();
    }
}
