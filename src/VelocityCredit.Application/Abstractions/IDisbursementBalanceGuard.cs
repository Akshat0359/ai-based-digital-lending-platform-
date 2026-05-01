namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Phase 02 §16.2 — pre-disbursement merchant-balance check. Wraps
/// <see cref="IRazorpayService.GetMerchantBalanceAsync"/> with the configured
/// safety-buffer policy so the handler does not need to know the buffer rule.
/// </summary>
public interface IDisbursementBalanceGuard
{
    /// <summary>
    /// Verifies that the Razorpay merchant balance is at least
    /// <paramref name="amount"/> + the configured safety buffer.
    /// </summary>
    /// <returns>
    /// <see cref="DisbursementBalanceCheckResult.Sufficient"/> when the transfer
    /// is allowed; otherwise a <c>NotSufficient</c> result with the current
    /// balance and required threshold for diagnostics / admin alerts.
    /// </returns>
    Task<DisbursementBalanceCheckResult> CheckAsync(decimal amount, CancellationToken ct = default);
}

/// <summary>Outcome of <see cref="IDisbursementBalanceGuard.CheckAsync"/>.</summary>
public sealed record DisbursementBalanceCheckResult
{
    public bool IsSufficient { get; init; }
    public decimal CurrentBalance { get; init; }
    public decimal RequiredBalance { get; init; }
    public string Currency { get; init; } = "INR";

    public static DisbursementBalanceCheckResult Sufficient(decimal balance, decimal required, string currency) =>
        new() { IsSufficient = true, CurrentBalance = balance, RequiredBalance = required, Currency = currency };

    public static DisbursementBalanceCheckResult NotSufficient(decimal balance, decimal required, string currency) =>
        new() { IsSufficient = false, CurrentBalance = balance, RequiredBalance = required, Currency = currency };
}
