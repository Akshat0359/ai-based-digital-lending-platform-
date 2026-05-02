using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Domain.Entities.Admin;

/// <summary>
/// Individual line item in a reconciliation report — represents one payment
/// matched (or unmatched) between Razorpay and the database.
/// </summary>
public class ReconciliationItem : BaseEntity
{
    /// <summary>Parent report ID (FK → ReconciliationReport.Id).</summary>
    public Guid ReportId { get; private set; }

    /// <summary>DB payment record (null if UnmatchedInRazorpay).</summary>
    public Guid? PaymentId { get; private set; }

    /// <summary>Razorpay payment_id (null if MissingInRazorpay).</summary>
    public string? RazorpayPaymentId { get; private set; }

    /// <summary>Razorpay settlement_id.</summary>
    public string? RazorpaySettlementId { get; private set; }

    /// <summary>Amount we expected (from DB or Razorpay depending on MatchStatus).</summary>
    public decimal ExpectedAmount { get; private set; }

    /// <summary>Amount from the other source.</summary>
    public decimal ActualAmount { get; private set; }

    /// <summary>ActualAmount - ExpectedAmount (0 for exact matches).</summary>
    public decimal Difference { get; private set; }

    public ReconciliationMatchStatus MatchStatus { get; private set; }
    public ReconciliationResolution Resolution { get; private set; } = ReconciliationResolution.Pending;

    public Guid? ResolvedBy { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? ResolutionNotes { get; private set; }

    // ── Denormalized display fields (avoids joins in list queries) ─────────
    public string? PaymentNumber { get; private set; }
    public string? LoanNumber { get; private set; }
    public string? BorrowerName { get; private set; }

    /// <summary>Razorpay processing fee from settlement.</summary>
    public decimal? RazorpayFee { get; private set; }

    /// <summary>GST on Razorpay fee.</summary>
    public decimal? RazorpayTax { get; private set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public ReconciliationReport? Report { get; private set; }

    // Private constructor for EF Core
    private ReconciliationItem() { }

    /// <summary>Creates a matched (or amount-mismatch) reconciliation item.</summary>
    public static ReconciliationItem CreateMatched(
        Guid reportId,
        Guid paymentId,
        string razorpayPaymentId,
        string? settlementId,
        decimal dbAmount,
        decimal razorpayAmount,
        decimal? fee,
        decimal? tax,
        string? paymentNumber,
        string? loanNumber,
        string? borrowerName)
    {
        var difference = MoneyConstants.Round(razorpayAmount - dbAmount);
        var status = Math.Abs(difference) <= 1.00m
            ? ReconciliationMatchStatus.Matched
            : ReconciliationMatchStatus.AmountMismatch;

        return new ReconciliationItem
        {
            ReportId = reportId,
            PaymentId = paymentId,
            RazorpayPaymentId = razorpayPaymentId,
            RazorpaySettlementId = settlementId,
            ExpectedAmount = MoneyConstants.Round(dbAmount),
            ActualAmount = MoneyConstants.Round(razorpayAmount),
            Difference = difference,
            MatchStatus = status,
            RazorpayFee = fee,
            RazorpayTax = tax,
            PaymentNumber = paymentNumber,
            LoanNumber = loanNumber,
            BorrowerName = borrowerName,
        };
    }

    /// <summary>Creates an item present in Razorpay but not in the database.</summary>
    public static ReconciliationItem CreateUnmatchedInRazorpay(
        Guid reportId,
        string razorpayPaymentId,
        string? settlementId,
        decimal amount,
        decimal? fee,
        decimal? tax)
    {
        return new ReconciliationItem
        {
            ReportId = reportId,
            PaymentId = null,
            RazorpayPaymentId = razorpayPaymentId,
            RazorpaySettlementId = settlementId,
            ExpectedAmount = 0m,
            ActualAmount = MoneyConstants.Round(amount),
            Difference = MoneyConstants.Round(amount),
            MatchStatus = ReconciliationMatchStatus.UnmatchedInRazorpay,
            RazorpayFee = fee,
            RazorpayTax = tax,
        };
    }

    /// <summary>Creates an item present in DB but not in Razorpay settlement.</summary>
    public static ReconciliationItem CreateMissingInRazorpay(
        Guid reportId,
        Guid paymentId,
        decimal dbAmount,
        string? paymentNumber,
        string? loanNumber,
        string? borrowerName)
    {
        return new ReconciliationItem
        {
            ReportId = reportId,
            PaymentId = paymentId,
            RazorpayPaymentId = null,
            ExpectedAmount = MoneyConstants.Round(dbAmount),
            ActualAmount = 0m,
            Difference = MoneyConstants.Round(-dbAmount),
            MatchStatus = ReconciliationMatchStatus.MissingInRazorpay,
            PaymentNumber = paymentNumber,
            LoanNumber = loanNumber,
            BorrowerName = borrowerName,
        };
    }

    /// <summary>
    /// Phase 04 §28 — Creates a reconciliation item produced by the disputes lane
    /// (chargeback adjustment ↔ <see cref="Domain.Entities.Payments.Dispute"/>).
    /// The lane re-uses <see cref="ReconciliationMatchStatus"/>:
    /// <list type="bullet">
    ///   <item>amount-tolerated match → <c>Matched</c></item>
    ///   <item>amount-mismatched match → <c>AmountMismatch</c></item>
    ///   <item>chargeback present, dispute absent in DB → <c>UnmatchedInRazorpay</c> (operational gap)</item>
    ///   <item>dispute Open/Lost in DB, no chargeback adjustment → <c>MissingInRazorpay</c></item>
    /// </list>
    /// Dispute-lane rows are tagged in <c>RazorpaySettlementId</c> with the
    /// <c>chargeback:</c> / <c>dispute:</c> prefix so admin UIs and queries can
    /// filter them apart from the payments lane without a schema change.
    /// </summary>
    public static ReconciliationItem CreateDisputeLane(
        Guid reportId,
        ReconciliationMatchStatus status,
        Guid? paymentDbId,
        string? razorpayPaymentId,
        string? razorpayDisputeId,
        string? adjustmentId,
        decimal expectedAmount,
        decimal actualAmount,
        decimal difference,
        string? paymentNumber)
    {
        var marker = adjustmentId is not null
            ? $"chargeback:{adjustmentId}"
            : razorpayDisputeId is not null
                ? $"dispute:{razorpayDisputeId}"
                : "dispute:";

        return new ReconciliationItem
        {
            ReportId = reportId,
            PaymentId = paymentDbId,
            RazorpayPaymentId = razorpayPaymentId,
            RazorpaySettlementId = marker,
            ExpectedAmount = MoneyConstants.Round(expectedAmount),
            ActualAmount = MoneyConstants.Round(actualAmount),
            Difference = MoneyConstants.Round(difference),
            MatchStatus = status,
            PaymentNumber = paymentNumber,
        };
    }

    /// <summary>Resolves this reconciliation item. Only Pending items can be resolved.</summary>
    public void Resolve(ReconciliationResolution resolution, Guid resolvedBy, string? notes)
    {
        if (Resolution != ReconciliationResolution.Pending)
            throw new InvalidOperationException(
                $"Cannot resolve item — already resolved as '{Resolution}'.");

        if (resolution == ReconciliationResolution.Pending)
            throw new ArgumentException(
                "Cannot resolve an item with Pending status; provide a concrete resolution.",
                nameof(resolution));

        if (resolvedBy == Guid.Empty)
            throw new ArgumentException(
                "Resolver user ID is required.", nameof(resolvedBy));

        if (resolution != ReconciliationResolution.ManuallyVerified
            && string.IsNullOrWhiteSpace(notes))
        {
            throw new ArgumentException(
                "Resolution notes are required unless resolution is ManuallyVerified.",
                nameof(notes));
        }

        Resolution = resolution;
        ResolvedBy = resolvedBy;
        ResolvedAt = DateTimeOffset.UtcNow;
        ResolutionNotes = notes;
    }
}
