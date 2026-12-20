using System.Text.RegularExpressions;

namespace ObjectStorage.Services.Buckets;

/// <summary>Bucket naming rules, modelled on S3: safe in URLs and on any file system.</summary>
public static partial class BucketNameRules
{
    public const int MinLength = 3;
    public const int MaxLength = 63;

    /// <summary>Returns an error message, or null when the name is valid.</summary>
    public static string? Validate(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Bucket name is required.";
        }

        if (name.Length < MinLength || name.Length > MaxLength)
        {
            return $"Bucket name must be between {MinLength} and {MaxLength} characters long.";
        }

        if (!AllowedPattern().IsMatch(name))
        {
            return "Bucket name may contain only lowercase Latin letters, digits and hyphens, and must start and end with a letter or digit.";
        }

        return null;
    }

    [GeneratedRegex("^[a-z0-9]([a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex AllowedPattern();
}
