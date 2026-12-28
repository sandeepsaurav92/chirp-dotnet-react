namespace Chirp.Core;

/// <summary>Derives a unique Chirp handle from an email address (used for Google sign-in).</summary>
public static class HandleGenerator
{
    public const int MaxHandleLength = 15;

    /// <summary>Handles are 3-15 characters: letters, numbers and underscores only.</summary>
    public static bool IsValidHandle(string handle) =>
        handle.Length is >= 3 and <= MaxHandleLength
        && handle.All(c => char.IsLetterOrDigit(c) || c == '_');

    /// <summary>
    /// Takes the email prefix, keeps only letters, digits and underscores,
    /// lowercases it, truncates to 15 characters, and appends a numeric
    /// suffix until the handle is unique among <paramref name="existingHandles"/>.
    /// </summary>
    public static string DeriveHandle(string email, IEnumerable<string> existingHandles)
    {
        var prefix = email.Split('@')[0];
        var cleaned = new string(prefix
            .Where(c => char.IsLetterOrDigit(c) || c == '_')
            .ToArray())
            .ToLowerInvariant()
            .Trim('_');

        if (cleaned.Length == 0)
        {
            cleaned = "user";
        }

        if (cleaned.Length > MaxHandleLength)
        {
            cleaned = cleaned[..MaxHandleLength];
        }

        var taken = new HashSet<string>(existingHandles, StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(cleaned))
        {
            return cleaned;
        }

        for (var suffix = 1; ; suffix++)
        {
            var suffixText = suffix.ToString();
            var basePart = cleaned.Length + suffixText.Length > MaxHandleLength
                ? cleaned[..(MaxHandleLength - suffixText.Length)]
                : cleaned;
            var candidate = basePart + suffixText;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
