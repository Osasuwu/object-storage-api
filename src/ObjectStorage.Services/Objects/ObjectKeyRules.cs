using ObjectStorage.Repositories;

namespace ObjectStorage.Services.Objects;

/// <summary>
/// Object key rules. '/' separates folders, so a key must not start or end with it and must
/// not contain empty segments.
/// </summary>
public static class ObjectKeyRules
{
    public const int MaxLength = ObjectStorageDbContext.ObjectKeyMaxLength;

    /// <returns>An error message, or null when the key is valid.</returns>
    public static string? Validate(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return "Object key is required.";
        }

        if (key.Length > MaxLength)
        {
            return $"Object key must be at most {MaxLength} characters long.";
        }

        if (key.Any(char.IsControl))
        {
            return "Object key must not contain control characters.";
        }

        if (key.StartsWith('/') || key.EndsWith('/') || key.Contains("//", StringComparison.Ordinal))
        {
            return "Object key must not start or end with '/' or contain empty segments.";
        }

        return null;
    }
}
