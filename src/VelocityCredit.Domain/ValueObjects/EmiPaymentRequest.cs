namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Immutable value object representing a request to pay an EMI.
/// Populated by the command handler after validation.
/// Passed between handler steps in the payment orchestration pipeline.
/// </summary>
public sealed record EmiPaymentRequest
{
    public Guid LoanId { get; init; }
    public Guid EmiId { get; init; }
    public Guid BorrowerId { get; init; }
    /// <summary>EMI TotalAmount + LateFee - PaidAmount.</summary>
    public decimal Amount { get; init; }
    public int InstallmentNumber { get; init; }
    /// <summary>Idempotency key: "vc-emi-{loanId}-{installmentNumber}".</summary>
    public string Receipt { get; init; } = string.Empty;
}
