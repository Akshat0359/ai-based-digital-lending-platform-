namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// GPT-based transaction categorization service (primary categorization path).
/// <para>
/// Given a deduplicated list of unique transaction descriptions paired with a
/// credit/debit flag, categorizes each entry against the 30-category taxonomy
/// defined in <c>TransactionCategoryTaxonomy</c>.
/// </para>
/// <para>
/// Implementations MUST be resilient to upstream failure: on any network,
/// timeout, rate-limit, or malformed-response error the method should return
/// <see langword="null"/> so the caller can fall back to the keyword-based
/// engine.
/// </para>
/// </summary>
public interface ITransactionCategorizationAiService
{
    /// <summary>
    /// Categorize a batch of unique transaction descriptions using OpenAI GPT.
    /// </summary>
    /// <param name="descriptions">
    /// Unique transaction descriptions paired with a credit/debit flag.
    /// <c>IsCredit = true</c> for credit (income) transactions, <c>false</c> for debits.
    /// Callers should deduplicate before invoking this method; implementations
    /// may also deduplicate defensively.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// A categorization result for each input description, or <see langword="null"/>
    /// if the API call failed and the caller should use the fallback engine.
    /// An empty input list yields an empty (but non-null) result.
    /// </returns>
    Task<IReadOnlyList<GptCategorizationResult>?> CategorizeAsync(
        IReadOnlyList<TransactionDescriptionInput> descriptions,
        CancellationToken cancellationToken = default);
}

/// <summary>Input row for categorization: unique description + credit/debit flag.</summary>
public sealed record TransactionDescriptionInput(string Description, bool IsCredit);

/// <summary>
/// Result of categorizing a single unique (Description, IsCredit) pair.
/// </summary>
/// <param name="Description">Original description (echoed back for mapping).</param>
/// <param name="IsCredit">Original credit/debit flag (echoed back for mapping).</param>
/// <param name="Category">One of the 30 category names from the taxonomy.</param>
/// <param name="SubCategory">Optional finer-grained category (e.g., bank/merchant name).</param>
/// <param name="Confidence">Model confidence in <c>[0, 1]</c>.</param>
/// <param name="IsLikelyRecurring">
/// Whether this transaction is likely to recur (complements the date-based
/// <c>RecurrenceDetector</c>).
/// </param>
public sealed record GptCategorizationResult(
    string Description,
    bool IsCredit,
    string Category,
    string? SubCategory,
    decimal Confidence,
    bool IsLikelyRecurring);
