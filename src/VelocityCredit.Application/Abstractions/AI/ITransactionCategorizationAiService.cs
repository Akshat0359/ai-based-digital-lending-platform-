namespace VelocityCredit.Application.Abstractions.AI;

/// <summary>
/// AI-powered transaction categorization service using GPT.
/// Batches unique (Description, IsCredit) pairs to minimize API token usage.
/// Falls back to the keyword engine when the API is unavailable.
/// </summary>
public interface ITransactionCategorizationAiService
{
    /// <summary>
    /// Categorizes a batch of unique transaction descriptions using GPT.
    /// </summary>
    /// <param name="descriptions">Unique (Description, IsCredit) pairs to categorize.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Categorization results for each input, or <c>null</c>
    /// if the service is unavailable (triggers keyword-engine fallback).
    /// </returns>
    Task<IReadOnlyList<GptCategorizationResult>?> CategorizeAsync(
        IReadOnlyList<TransactionDescriptionInput> descriptions,
        CancellationToken cancellationToken);
}

/// <summary>Input to the GPT categorization batch — one unique (description, direction) pair.</summary>
/// <param name="Description">Raw transaction description from the bank statement.</param>
/// <param name="IsCredit">True for credit (income) transactions; false for debit (expense).</param>
public record TransactionDescriptionInput(string Description, bool IsCredit);

/// <summary>Result returned by GPT for a single (Description, IsCredit) pair.</summary>
/// <param name="Description">The original description (used as lookup key).</param>
/// <param name="IsCredit">The original direction flag (used as lookup key).</param>
/// <param name="Category">Assigned category from the 30-category taxonomy.</param>
/// <param name="SubCategory">Optional sub-category (e.g. merchant name).</param>
/// <param name="Confidence">Model confidence 0.0–1.0.</param>
/// <param name="IsLikelyRecurring">
/// GPT hint used in the recurrence scoring formula:
/// RecurrenceScore += 0.2 if true.
/// </param>
public record GptCategorizationResult(
    string Description,
    bool IsCredit,
    string Category,
    string? SubCategory,
    decimal Confidence,
    bool IsLikelyRecurring);
