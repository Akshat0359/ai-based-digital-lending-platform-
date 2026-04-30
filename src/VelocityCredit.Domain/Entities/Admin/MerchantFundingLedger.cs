using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// A row in the merchant funding ledger — every top-up from Velocity Credit's
/// nodal account into Razorpay, every disbursement out to a borrower, and every
/// manual adjustment, in a single append-only stream. Used for the funding
/// pre-check (WS-8) and the daily runway projection.
/// </summary>
/// <remarks>
/// Defined in <c>01-OVERVIEW_AND_DOMAIN.md</c> §3.4 (closes gaps §6.7, §6.12, §6.17).
/// </remarks>
public class MerchantFundingLedger : BaseEntity
{
    public const string SourceRazorpayBalanceApi = "RazorpayBalanceApi";
    public const string SourceBankStatementImport = "BankStatementImport";
    public const string SourceManualAdjustment = "ManualAdjustment";

    public DateTime OccurredAt { get; set; }

    public FundingDirection Direction { get; set; }

    /// <summary>
    /// Always positive — sign is implicit in <see cref="Direction"/>:
    /// <see cref="FundingDirection.TopUp"/> credits the merchant balance,
    /// <see cref="FundingDirection.Disbursement"/> debits it, and
    /// <see cref="FundingDirection.Adjustment"/> follows the value of <see cref="SignedAmount"/>.
    /// </summary>
    public decimal Amount { get; set; }

    public string Currency { get; set; } = MoneyConstants.DefaultCurrency;

    /// <summary>Optional balance snapshot when known (e.g. from Razorpay's <c>/v1/balance</c> response).</summary>
    public decimal? BalanceAfter { get; set; }

    /// <summary>One of the <c>Source*</c> constants on this class (free-text up to 64 chars).</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>UTR / TRN / settlement-id. Optional but unique per <see cref="Source"/> when populated.</summary>
    public string? ReferenceId { get; set; }

    /// <summary>FK when <see cref="Direction"/> is <see cref="FundingDirection.Disbursement"/>.</summary>
    public Guid? RelatedDisbursementTransferId { get; set; }

    /// <summary>Free-text note (max 1000 chars).</summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Signed amount: positive for inflows (TopUp), negative for outflows (Disbursement).
    /// For <see cref="FundingDirection.Adjustment"/> the entry's sign is preserved as supplied
    /// by the admin via <see cref="RecordAdjustment"/>.
    /// </summary>
    public decimal SignedAmount { get; private set; }

    // ── Domain Factories ──────────────────────────────────────────────────────

    /// <summary>Factory for a top-up row (Velocity bank → Razorpay).</summary>
    public static MerchantFundingLedger RecordTopUp(
        DateTime occurredAt,
        decimal amount,
        string source,
        string? referenceId,
        decimal? balanceAfter,
        string? notes = null)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Top-up amount must be greater than 0.");
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return new MerchantFundingLedger
        {
            OccurredAt = occurredAt,
            Direction = FundingDirection.TopUp,
            Amount = MoneyConstants.Round(amount),
            SignedAmount = MoneyConstants.Round(amount),
            Source = source,
            ReferenceId = referenceId,
            BalanceAfter = balanceAfter,
            Notes = notes,
        };
    }

    /// <summary>Factory for a disbursement row (Razorpay → borrower).</summary>
    public static MerchantFundingLedger RecordDisbursement(
        DateTime occurredAt,
        decimal amount,
        Guid disbursementTransferId,
        string source,
        string? referenceId,
        decimal? balanceAfter,
        string? notes = null)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Disbursement amount must be greater than 0.");
        if (disbursementTransferId == Guid.Empty)
            throw new ArgumentException("DisbursementTransferId must be supplied.", nameof(disbursementTransferId));
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return new MerchantFundingLedger
        {
            OccurredAt = occurredAt,
            Direction = FundingDirection.Disbursement,
            Amount = MoneyConstants.Round(amount),
            SignedAmount = -MoneyConstants.Round(amount),
            RelatedDisbursementTransferId = disbursementTransferId,
            Source = source,
            ReferenceId = referenceId,
            BalanceAfter = balanceAfter,
            Notes = notes,
        };
    }

    /// <summary>
    /// Factory for a manual adjustment. <paramref name="signedAmount"/> may be positive (credit)
    /// or negative (debit); <see cref="Amount"/> stores the magnitude.
    /// </summary>
    public static MerchantFundingLedger RecordAdjustment(
        DateTime occurredAt,
        decimal signedAmount,
        Guid adminUserId,
        string notes,
        string? referenceId = null)
    {
        if (signedAmount == 0)
            throw new ArgumentOutOfRangeException(nameof(signedAmount), "Adjustment amount cannot be zero.");
        if (adminUserId == Guid.Empty)
            throw new ArgumentException("AdminUserId must be supplied.", nameof(adminUserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(notes);

        return new MerchantFundingLedger
        {
            OccurredAt = occurredAt,
            Direction = FundingDirection.Adjustment,
            Amount = MoneyConstants.Round(Math.Abs(signedAmount)),
            SignedAmount = MoneyConstants.Round(signedAmount),
            Source = SourceManualAdjustment,
            ReferenceId = referenceId,
            Notes = notes,
            CreatedBy = adminUserId.ToString(),
        };
    }
}
