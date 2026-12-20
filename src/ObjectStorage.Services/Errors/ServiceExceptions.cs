namespace ObjectStorage.Services.Errors;

/// <summary>
/// Base for business-rule failures. The API layer maps each subtype to an HTTP status and a
/// ProblemDetails body; services stay unaware of HTTP.
/// </summary>
public abstract class ServiceException(string title, string detail) : Exception(detail)
{
    public string Title { get; } = title;

    public string Detail { get; } = detail;
}

/// <summary>The requested resource does not exist.</summary>
public class NotFoundException(string detail) : ServiceException("Resource not found", detail);

/// <summary>The input is invalid; <see cref="Errors"/> lists messages per field.</summary>
public class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : ServiceException("Validation failed", "One or more fields are invalid.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;

    public ValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] })
    {
    }
}

/// <summary>The request conflicts with the current state of the resource.</summary>
public class ConflictException(string detail, IReadOnlyDictionary<string, object?>? extensions = null)
    : ServiceException("Conflict", detail)
{
    /// <summary>Extra machine-readable fields copied into the ProblemDetails body.</summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();
}
