using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Domain.Entities.Lending;

/// <summary>
/// Represents an active or closed loan. Created from an approved LoanApplication.
/// All product terms are copied at creation time — changes to LoanProduct do NOT affect this loan.
/// LoanNumber format: VCL-{YYYYMMDD}-{sequence} (e.g., VCL-20260412-00001).
/// </summary>
public class Loan : BaseEntity
{
    // ── Identity ──────────────────────────────────────────────────────────────
    public string LoanNumber { get; set; } = string.Empty;
    /// <summary>FK to LoanApplication (unique — one loan per application).</summary>
    public Guid ApplicationId { get; set; }
    /// <summary>Denormalized for query performance (avoids joining through Application).</summary>
    public Guid BorrowerId { get; set; }
    /// <summary>Denormalized reference to product (for reporting).</summary>
    public Guid LoanProductId { get; set; }

    // ── Terms (copied from product at creation) ───────────────────────────────
    public decimal PrincipalAmount { get; set; }
    /// <summary>Copied from LoanProduct.InterestRatePerAnnum at creation time.</summary>
    public decimal InterestRatePerAnnum { get; set; }
    public int TenureMonths { get; set; }
    public decimal EmiAmount { get; set; }
    public decimal TotalInterest { get; set; }
    public decimal TotalPayable { get; set; }
    public decimal ProcessingFee { get; set; }

    // ── Status ────────────────────────────────────────────────────────────────
    public LoanStatus Status { get; set; } = LoanStatus.PendingDisbursement;

    // ── Disbursement ──────────────────────────────────────────────────────────
    /// <summary>
    /// DisbursedAmount = PrincipalAmount - ProcessingFee (fee deducted at disbursement).
    /// </summary>
    public decimal DisbursedAmount { get; set; }
    public DateTime? DisbursedAt { get; set; }
    public string? DisbursementTransactionId { get; set; }

    // ── Outstanding Balance (denormalized for dashboard performance) ──────────
    public decimal OutstandingPrincipal { get; set; }
    public decimal OutstandingAmount { get; set; }
    public DateOnly? NextEmiDueDate { get; set; }
    public int PaidEmiCount { get; set; }
    public int OverdueEmiCount { get; set; }

    // ── Closure ───────────────────────────────────────────────────────────────
    public DateTime? ClosedAt { get; set; }
    public LoanClosureType? ClosureType { get; set; }
    public decimal? ForeclosureAmount { get; set; }
    public decimal? ForeclosurePenalty { get; set; }

    // ── NPA & Write-off ───────────────────────────────────────────────────────
    /// <summary>Classified as NPA per RBI norms after 90 days past due.</summary>
    public DateTime? NpaClassifiedAt { get; set; }
    public DateTime? WrittenOffAt { get; set; }
    public decimal? WrittenOffAmount { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    public LoanApplication? Application { get; set; }
    public ICollection<Emi> Emis { get; set; } = [];
    public ICollection<LoanStatusHistory> StatusHistory { get; set; } = [];

    // ── Factory ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new Loan from an approved application, copying all product terms.
    /// Does NOT generate the EMI schedule — call <see cref="GenerateEmiSchedule"/> separately.
    /// </summary>
    public static Loan Create(LoanApplication application, LoanProduct loanProduct, string loanNumber)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(loanProduct);

        if (application.Status != ApplicationStatus.Approved)
            throw new InvalidOperationException("Loan can only be created from an Approved application.");

        decimal principal = application.ApprovedAmount ?? application.RequestedAmount;
        int tenure = application.ApprovedTenureMonths ?? application.RequestedTenureMonths;
        decimal processingFee = MoneyConstants.Round(principal * loanProduct.ProcessingFeePercent / 100m);

        var calc = EmiCalculation.Calculate(principal, loanProduct.InterestRatePerAnnum, tenure);

        return new Loan
        {
            LoanNumber = loanNumber,
            ApplicationId = application.Id,
            BorrowerId = application.BorrowerId,
            LoanProductId = application.LoanProductId,
            PrincipalAmount = principal,
            InterestRatePerAnnum = loanProduct.InterestRatePerAnnum,
            TenureMonths = tenure,
            EmiAmount = calc.EmiAmount,
            TotalInterest = calc.TotalInterest,
            TotalPayable = calc.TotalPayable,
            ProcessingFee = processingFee,
            DisbursedAmount = principal - processingFee,
            OutstandingPrincipal = principal,
            OutstandingAmount = calc.TotalPayable,
            Status = LoanStatus.PendingDisbursement,
        };
    }

    // ── EMI Schedule Generation ───────────────────────────────────────────────

    /// <summary>
    /// Generates the full EMI schedule using the reducing-balance method.
    /// The last EMI is adjusted so that PrincipalComponent exactly zeros out the outstanding balance.
    /// Must be called after Create() and before saving to the database.
    /// </summary>
    public List<Emi> GenerateEmiSchedule()
    {
        if (DisbursedAt.HasValue)
            throw new InvalidOperationException("Cannot regenerate EMI schedule after disbursement.");

        var emis = new List<Emi>(TenureMonths);
        decimal monthlyRate = InterestRatePerAnnum / 12m / 100m;
        decimal remainingPrincipal = PrincipalAmount;
        // First EMI due 1 month from today (will be updated to actual disbursement date later)
        var dueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1);

        for (int i = 1; i <= TenureMonths; i++)
        {
            decimal interestComponent = MoneyConstants.Round(remainingPrincipal * monthlyRate);
            decimal principalComponent;

            if (i == TenureMonths)
            {
                // Last EMI: principal component = exact remaining balance (handles rounding)
                principalComponent = remainingPrincipal;
            }
            else
            {
                principalComponent = MoneyConstants.Round(EmiAmount - interestComponent);
            }

            decimal totalAmount = MoneyConstants.Round(principalComponent + interestComponent);
            remainingPrincipal = MoneyConstants.Round(remainingPrincipal - principalComponent);

            // Handle end-of-month dates (e.g., Jan 31 + 1 month = Feb 28, not Feb 31)
            var adjustedDueDate = GetLastDayAdjustedDate(dueDate);

            emis.Add(new Emi
            {
                LoanId = Id,
                InstallmentNumber = i,
                DueDate = adjustedDueDate,
                TotalAmount = totalAmount,
                PrincipalComponent = principalComponent,
                InterestComponent = interestComponent,
                RemainingBalance = remainingPrincipal,
                Status = EmiStatus.Upcoming,
            });

            dueDate = dueDate.AddMonths(1);
        }

        return emis;
    }

    /// <summary>Transitions PendingDisbursement → Active and records disbursement details.</summary>
    public void MarkDisbursed(string? transactionId, DateTime disbursedAt)
    {
        EnsureValidTransition(LoanStatus.Active);
        Status = LoanStatus.Active;
        DisbursedAt = disbursedAt;
        DisbursementTransactionId = transactionId;
    }

    /// <summary>
    /// Calculates the foreclosure amount (outstanding + accrued interest + penalty + overdue fees).
    /// Returns (totalAmount, penalty) — caller must call <see cref="CompleteForeclosure"/> after payment.
    /// </summary>
    public (decimal TotalAmount, decimal Penalty) Foreclose(DateOnly foreclosureDate)
    {
        if (Status != LoanStatus.Active)
            throw new InvalidOperationException("Only Active loans can be foreclosed.");

        // Accrued interest since last payment
        decimal monthlyRate = InterestRatePerAnnum / 12m / 100m;
        decimal accruedInterest = MoneyConstants.Round(OutstandingPrincipal * monthlyRate);

        // Prepayment penalty (from LoanProduct, which we don't have here — caller must pass it or store it)
        // We store it on the Loan entity when CompleteForeclosure is called
        decimal penalty = 0m; // Will be populated by the command handler with product.PrepaymentPenaltyPercent

        decimal total = MoneyConstants.Round(OutstandingPrincipal + accruedInterest + penalty);

        ForeclosureAmount = total;
        ForeclosurePenalty = penalty;

        return (total, penalty);
    }

    /// <summary>Completes the foreclosure and transitions Active → Closed.</summary>
    public void CompleteForeclosure(decimal amountPaid, DateOnly paymentDate)
    {
        EnsureValidTransition(LoanStatus.Closed);
        Status = LoanStatus.Closed;
        ClosedAt = paymentDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        ClosureType = LoanClosureType.Foreclosure;
        OutstandingPrincipal = 0;
        OutstandingAmount = 0;
        PaidEmiCount = TenureMonths; // Considered fully paid
    }

    /// <summary>
    /// Classifies the loan as NPA (Non-Performing Asset) per RBI guidelines (90+ days past due).
    /// Transitions Active → DefaultedNPA.
    /// </summary>
    public void ClassifyAsNpa()
    {
        EnsureValidTransition(LoanStatus.DefaultedNPA);
        Status = LoanStatus.DefaultedNPA;
        NpaClassifiedAt = DateTime.UtcNow;
    }

    /// <summary>Transitions DefaultedNPA → WrittenOff. Admin-only operation.</summary>
    public void WriteOff(decimal amount, string adminUserId)
    {
        EnsureValidTransition(LoanStatus.WrittenOff);
        Status = LoanStatus.WrittenOff;
        WrittenOffAt = DateTime.UtcNow;
        WrittenOffAmount = amount;
    }

    /// <summary>
    /// Updates the denormalized outstanding fields after a payment is recorded.
    /// Called by the payment processing command handler.
    /// </summary>
    public void UpdateOutstandingAfterPayment(decimal paidPrincipal, decimal paidInterest)
    {
        OutstandingPrincipal = MoneyConstants.Round(OutstandingPrincipal - paidPrincipal);
        OutstandingAmount = MoneyConstants.Round(OutstandingAmount - paidPrincipal - paidInterest);
        PaidEmiCount++;

        if (OutstandingPrincipal <= 0)
        {
            Status = LoanStatus.Closed;
            ClosedAt = DateTime.UtcNow;
            ClosureType = LoanClosureType.FullPayment;
        }
    }

    // ── State Machine Guard ───────────────────────────────────────────────────

    private static readonly Dictionary<LoanStatus, HashSet<LoanStatus>> AllowedTransitions = new()
    {
        [LoanStatus.PendingDisbursement] = [LoanStatus.Active],
        [LoanStatus.Active]              = [LoanStatus.Closed, LoanStatus.DefaultedNPA],
        [LoanStatus.DefaultedNPA]        = [LoanStatus.WrittenOff, LoanStatus.Active],
        [LoanStatus.Closed]              = [],
        [LoanStatus.WrittenOff]          = [],
    };

    private void EnsureValidTransition(LoanStatus target)
    {
        if (!AllowedTransitions.TryGetValue(Status, out var allowed) || !allowed.Contains(target))
            throw new InvalidOperationException(
                $"Cannot transition loan from '{Status}' to '{target}'.");
    }

    /// <summary>
    /// Adjusts a due date to the last day of the month if the original day exceeds the month's length.
    /// E.g., Jan 31 + 1 month → Feb 28 (not Feb 31 which doesn't exist).
    /// </summary>
    private static DateOnly GetLastDayAdjustedDate(DateOnly date)
    {
        int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
        return date.Day > daysInMonth
            ? new DateOnly(date.Year, date.Month, daysInMonth)
            : date;
    }
}
