using VelocityCredit.Domain.Entities.Payments;

namespace VelocityCredit.Application.Abstractions.Repositories.Payments;

/// <summary>Repository for auto-debit mandate data access.</summary>
public interface IAutoDebitMandateRepository
{
    Task<AutoDebitMandate?> GetByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);
    Task<AutoDebitMandate?> GetActiveMandateByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the mandate whose <c>RazorpaySubscriptionId</c> matches the supplied id,
    /// or <c>null</c> when no such mandate exists. Used by the subscription webhook
    /// handlers to resolve recurring-charge events back to a domain mandate.
    /// </summary>
    Task<AutoDebitMandate?> GetByRazorpaySubscriptionIdAsync(string razorpaySubscriptionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recently created mandate for the loan regardless of
    /// status, or <c>null</c> when the loan has never had a mandate. Used by
    /// the setup flow to detect in-flight (Created/Authenticated) mandates in
    /// addition to Active ones so a second setup call can't spawn a duplicate
    /// Razorpay subscription.
    /// </summary>
    Task<AutoDebitMandate?> GetLatestByLoanIdAsync(Guid loanId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Phase 02 §11.7 — returns mandates that have been stuck in
    /// <see cref="VelocityCredit.Domain.Enums.MandateStatus.Created"/> longer
    /// than <paramref name="threshold"/>. Used by <c>MandateStuckJob</c> to
    /// flag e-mandate authorisations the borrower never completed.
    /// </summary>
    Task<IReadOnlyList<AutoDebitMandate>> GetStuckCreatedOlderThanAsync(
        DateTime threshold, CancellationToken cancellationToken = default);

    Task<AutoDebitMandate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AutoDebitMandate> AddAsync(AutoDebitMandate mandate, CancellationToken cancellationToken = default);
    Task UpdateAsync(AutoDebitMandate mandate, byte[] originalRowVersion, CancellationToken cancellationToken = default);
}
