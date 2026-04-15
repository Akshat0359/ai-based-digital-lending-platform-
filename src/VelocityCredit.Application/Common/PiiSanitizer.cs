using System.Text.RegularExpressions;

namespace VelocityCredit.Application.Common;

/// <summary>
/// Provides PII (Personally Identifiable Information) sanitization for Indian
/// financial identifiers such as Aadhaar and PAN numbers.
/// Use <see cref="SanitizeAll"/> before logging or persisting user-supplied text.
/// </summary>
public static partial class PiiSanitizer
{
    private const string AadhaarReplacement = "[REDACTED_AADHAAR]";
    private const string PanReplacement = "[REDACTED_PAN]";

    /// <summary>
    /// Replaces all Aadhaar numbers in the input with <c>[REDACTED_AADHAAR]</c>.
    /// Supports space-separated (2345 6789 0123) and hyphen-separated (2345-6789-0123) formats.
    /// </summary>
    /// <param name="input">The text that may contain Aadhaar numbers.</param>
    /// <returns>The text with Aadhaar numbers redacted. Returns <see cref="string.Empty"/> for <c>null</c> or empty input.</returns>
    public static string RedactAadhaar(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        return AadhaarRegex().Replace(input, AadhaarReplacement);
    }

    /// <summary>
    /// Replaces all PAN numbers in the input with <c>[REDACTED_PAN]</c>.
    /// Matches the standard 10-character Indian PAN format (e.g., ABCPD1234E).
    /// </summary>
    /// <param name="input">The text that may contain PAN numbers.</param>
    /// <returns>The text with PAN numbers redacted. Returns <see cref="string.Empty"/> for <c>null</c> or empty input.</returns>
    public static string RedactPan(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        return PanRegex().Replace(input, PanReplacement);
    }

    /// <summary>
    /// Applies both Aadhaar and PAN redaction to the input.
    /// This is the recommended entry point for sanitizing arbitrary text before
    /// it reaches logs, audit trails, or external systems.
    /// </summary>
    /// <param name="input">The text to sanitize.</param>
    /// <returns>The fully sanitized text.</returns>
    public static string SanitizeAll(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return input ?? string.Empty;

        var result = RedactAadhaar(input);
        return RedactPan(result);
    }

    /// <summary>
    /// Performs a quick check to determine whether the input contains any
    /// detectable PII (Aadhaar or PAN) without allocating a replacement string.
    /// </summary>
    /// <param name="input">The text to inspect.</param>
    /// <returns><c>true</c> if Aadhaar or PAN patterns are found; otherwise <c>false</c>.</returns>
    public static bool ContainsPii(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return false;

        return AadhaarRegex().IsMatch(input) || PanRegex().IsMatch(input);
    }

    // Aadhaar: 12 digits starting with 2-9, optional space/hyphen separators.
    // Word boundaries reduce false positives against longer digit sequences.
    [GeneratedRegex(@"\b[2-9]\d{3}[\s-]?\d{4}[\s-]?\d{4}\b", RegexOptions.Compiled)]
    private static partial Regex AadhaarRegex();

    // PAN: 5 letters (4th is entity type) + 4 digits + 1 check letter.
    [GeneratedRegex(@"\b[A-Z]{3}[PCHABGJLFT][A-Z]\d{4}[A-Z]\b", RegexOptions.Compiled)]
    private static partial Regex PanRegex();
}
