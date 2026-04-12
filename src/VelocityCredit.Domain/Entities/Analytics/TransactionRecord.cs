using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Analytics;

/// <summary>
/// A single parsed transaction from a bank statement. Normalised into a consistent
/// format regardless of source bank or file type.
/// </summary>
public class TransactionRecord : BaseEntity
{
    // ── Relationships ─────────────────────────────────────────────────────────
    public Guid TransactionLogId { get; set; }

    // ── Transaction Details ───────────────────────────────────────────────────
    /// <summary>Row number in original file (for error reporting).</summary>
    public int RowNumber { get; set; }
    public DateOnly TransactionDate { get; set; }
    /// <summary>Raw transaction description from bank.</summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>Transaction amount as parsed from the source data.</summary>
    public decimal Amount { get; set; }
    public TransactionType TransactionType { get; set; }
    public decimal? RunningBalance { get; set; }

    // ── Categorisation ────────────────────────────────────────────────────────
    /// <summary>Assigned by categorisation engine.</summary>
    public string Category { get; set; } = string.Empty;
    public string? SubCategory { get; set; }
    /// <summary>1.0 for keyword match, lower for fuzzy matches.</summary>
    public decimal CategoryConfidence { get; set; } = 1.0m;

    // ── Recurrence ────────────────────────────────────────────────────────────
    public bool IsRecurring { get; set; }
    /// <summary>"Monthly", "Weekly", etc. (if recurring).</summary>
    public string? RecurrencePattern { get; set; }

    // ── Reference ─────────────────────────────────────────────────────────────
    /// <summary>UTR, cheque number, or UPI reference from description.</summary>
    public string? ReferenceNumber { get; set; }

    // ── User Override ─────────────────────────────────────────────────────────
    /// <summary>If user manually re-categorised this transaction.</summary>
    public string? UserCategoryOverride { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public TransactionLog? TransactionLog { get; set; }

    // ── Domain Methods ────────────────────────────────────────────────────────

    /// <summary>
    /// Overrides the category assigned by the engine. Original Category is preserved for audit.
    /// </summary>
    public void OverrideCategory(string newCategory, string? newSubCategory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newCategory);
        UserCategoryOverride = newCategory;
        SubCategory = newSubCategory;
    }

    /// <summary>Returns UserCategoryOverride if set; otherwise the engine-assigned Category.</summary>
    public string GetEffectiveCategory() => UserCategoryOverride ?? Category;
}
