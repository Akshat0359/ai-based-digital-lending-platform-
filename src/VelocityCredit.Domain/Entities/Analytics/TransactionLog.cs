using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Analytics;

/// <summary>
/// Represents an uploaded bank statement file. Tracks upload, parsing status,
/// and links to extracted transaction records.
/// </summary>
public class TransactionLog : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid UserId { get; set; }
    public Guid? BorrowerId { get; set; }

    // ── File Details ──────────────────────────────────────────────────────────
    public string FileName { get; set; } = string.Empty;
    /// <summary>UUID-based stored name (security — never expose original name).</summary>
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public FileFormat FileFormat { get; set; }

    // ── Bank Details ──────────────────────────────────────────────────────────
    public string? BankName { get; set; }
    public string? AccountNumberLast4 { get; set; }

    // ── Parse Status ──────────────────────────────────────────────────────────
    public ParseStatus ParseStatus { get; set; } = ParseStatus.Pending;
    public DateTime? ParsedAt { get; set; }
    public int RecordCount { get; set; }
    /// <summary>JSON array of parse error details.</summary>
    public string? ParseErrors { get; set; }
    public long? ParseDurationMs { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ICollection<TransactionRecord> TransactionRecords { get; set; } = [];
    public FinancialStatement? FinancialStatement { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>Transitions Pending → Parsing.</summary>
    public void StartParsing()
    {
        if (ParseStatus != ParseStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot start parsing from status '{ParseStatus}'.");

        ParseStatus = ParseStatus.Parsing;
    }

    /// <summary>Transitions Parsing → Parsed (all rows successful).</summary>
    public void CompleteParsing(int recordCount, DateTime parsedAt, long durationMs)
    {
        if (ParseStatus != ParseStatus.Parsing)
            throw new InvalidOperationException(
                $"Cannot complete parsing from status '{ParseStatus}'.");

        ArgumentOutOfRangeException.ThrowIfNegative(recordCount);
        ArgumentOutOfRangeException.ThrowIfNegative(durationMs);

        ParseStatus = ParseStatus.Parsed;
        RecordCount = recordCount;
        ParsedAt = parsedAt;
        ParseDurationMs = durationMs;
    }

    /// <summary>Transitions Parsing → PartiallyParsed (some rows had errors).</summary>
    public void CompleteWithErrors(int recordCount, string errors, DateTime parsedAt, long durationMs)
    {
        if (ParseStatus != ParseStatus.Parsing)
            throw new InvalidOperationException(
                $"Cannot complete parsing with errors from status '{ParseStatus}'.");

        ArgumentOutOfRangeException.ThrowIfNegative(recordCount);
        ArgumentException.ThrowIfNullOrWhiteSpace(errors);
        ArgumentOutOfRangeException.ThrowIfNegative(durationMs);

        ParseStatus = ParseStatus.PartiallyParsed;
        RecordCount = recordCount;
        ParseErrors = errors;
        ParsedAt = parsedAt;
        ParseDurationMs = durationMs;
    }

    /// <summary>Transitions Parsing → Failed (parsing failed entirely).</summary>
    public void FailParsing(string errors, DateTime parsedAt)
    {
        if (ParseStatus != ParseStatus.Parsing)
            throw new InvalidOperationException(
                $"Cannot fail parsing from status '{ParseStatus}'.");

        ParseStatus = ParseStatus.Failed;
        ParseErrors = errors;
        ParsedAt = parsedAt;
    }
}
