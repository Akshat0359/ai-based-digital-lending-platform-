using System.Text.RegularExpressions;

namespace VelocityCredit.Application.Common;

/// <summary>
/// Provides input sanitization and validation methods for security-sensitive data.
/// All Razorpay IDs, file names, and category names must be validated before use.
/// </summary>
public static partial class InputSanitizer
{
    /// <summary>
    /// Known transaction categories that the categorization engine supports.
    /// Any category override must be from this list.
    /// </summary>
    private static readonly HashSet<string> KnownCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Salary Income",
        "Freelance",
        "Interest Income",
        "Refund",
        "EMI / Loan",
        "Rent",
        "Groceries",
        "Utilities",
        "Insurance",
        "Fuel",
        "Education",
        "Medical",
        "Shopping",
        "Entertainment",
        "ATM / Cash",
        "Transfer",
        "Other"
    };

    /// <summary>
    /// Characters that are not allowed in file names for security.
    /// Includes path separators and special characters that could enable path traversal.
    /// </summary>
    private static readonly char[] DangerousFileNameChars =
        ['/', '\\', ':', '*', '?', '"', '<', '>', '|', '\0', '\n', '\r'];

    /// <summary>
    /// Validates a Razorpay ID (order_id, payment_id, etc.) against the expected pattern.
    /// IDs must only contain alphanumeric characters and underscores.
    /// </summary>
    /// <param name="razorpayId">The Razorpay ID to validate.</param>
    /// <returns>True if the ID matches the expected pattern; false otherwise.</returns>
    public static bool IsValidRazorpayId(string? razorpayId)
    {
        if (string.IsNullOrWhiteSpace(razorpayId))
            return false;

        return RazorpayIdRegex().IsMatch(razorpayId);
    }

    /// <summary>
    /// Sanitizes a file name by removing path separators and dangerous characters.
    /// Returns only the file name portion (no directory path).
    /// </summary>
    /// <param name="fileName">The original file name to sanitize.</param>
    /// <returns>The sanitized file name, or empty string if input is null/empty.</returns>
    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return string.Empty;

        // Remove dangerous characters first so Path.GetFileName does not throw
        // on illegal path characters (e.g., \0, \n).
        var cleaned = fileName;
        foreach (var c in DangerousFileNameChars)
        {
            cleaned = cleaned.Replace(c.ToString(), string.Empty);
        }

        if (string.IsNullOrWhiteSpace(cleaned))
            return string.Empty;

        // Extract just the file name (strip any directory path)
        var name = Path.GetFileName(cleaned);

        // Remove leading/trailing dots and spaces (prevent hidden files, trailing dots)
        name = name.Trim('.', ' ');

        // If nothing remains, return a safe default
        return string.IsNullOrWhiteSpace(name) ? string.Empty : name;
    }

    /// <summary>
    /// Validates that a category name is in the known categories list.
    /// Prevents injection via category override.
    /// </summary>
    /// <param name="category">The category name to validate.</param>
    /// <returns>True if the category is known; false otherwise.</returns>
    public static bool IsValidCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return false;

        return KnownCategories.Contains(category);
    }

    /// <summary>
    /// Gets the list of known valid categories.
    /// Returns a defensive copy so callers cannot mutate the backing allowlist.
    /// </summary>
    public static IReadOnlyCollection<string> GetKnownCategories()
        => new List<string>(KnownCategories).AsReadOnly();

    /// <summary>
    /// HTML-encodes a string to prevent injection when inserting user data into templates.
    /// </summary>
    /// <param name="input">The raw input string.</param>
    /// <returns>The HTML-encoded string, or empty string if input is null.</returns>
    public static string HtmlEncode(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        return System.Net.WebUtility.HtmlEncode(input);
    }

    /// <summary>
    /// Validates an IFSC code against the standard Indian banking format.
    /// Format: 4 alpha + 0 + 6 alphanumeric (e.g., HDFC0001234).
    /// </summary>
    /// <param name="ifsc">The IFSC code to validate.</param>
    /// <returns>True if the IFSC code matches the expected format.</returns>
    public static bool IsValidIfscCode(string? ifsc)
    {
        if (string.IsNullOrWhiteSpace(ifsc))
            return false;

        return IfscRegex().IsMatch(ifsc);
    }

    [GeneratedRegex(@"^[a-zA-Z0-9_]+$", RegexOptions.Compiled)]
    private static partial Regex RazorpayIdRegex();

    [GeneratedRegex(@"^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.Compiled)]
    private static partial Regex IfscRegex();
}
