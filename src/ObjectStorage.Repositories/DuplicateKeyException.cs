namespace ObjectStorage.Repositories;

/// <summary>
/// A write violated a unique constraint. Raised when a concurrent request wins the race
/// that the service-level uniqueness check cannot see.
/// </summary>
public class DuplicateKeyException(string message, Exception innerException) : Exception(message, innerException);
