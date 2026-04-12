using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

// ── DTOs ─────────────────────────────────────────────────────────────────────

/// <summary>Loan summary for list views.</summary>
public sealed class LoanSummaryDto
{
    public Guid Id { get; init; }
    public string LoanNumber { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public LoanProductType ProductType { get; init; }
    public decimal PrincipalAmount { get; init; }
    public decimal EmiAmount { get; init; }
    public int TenureMonths { get; init; }
    public LoanStatus Status { get; init; }
    public DateOnly? NextEmiDueDate { get; init; }
    public decimal OutstandingAmount { get; init; }
    public int OverdueEmiCount { get; init; }
}

/// <summary>Full loan detail including EMI schedule and status history.</summary>
public sealed class LoanDetailDto
{
    public Guid Id { get; init; }
    public string LoanNumber { get; init; } = string.Empty;
    public Guid ApplicationId { get; init; }
    public string ApplicationNumber { get; init; } = string.Empty;
    public Guid BorrowerId { get; init; }
    public string BorrowerName { get; init; } = string.Empty;
    public Guid LoanProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;

    public decimal PrincipalAmount { get; init; }
    public decimal InterestRatePerAnnum { get; init; }
    public int TenureMonths { get; init; }
    public decimal EmiAmount { get; init; }
    public decimal TotalInterest { get; init; }
    public decimal TotalPayable { get; init; }
    public decimal ProcessingFee { get; init; }

    public LoanStatus Status { get; init; }
    public decimal? DisbursedAmount { get; init; }
    public DateTime? DisbursedAt { get; init; }

    public decimal OutstandingPrincipal { get; init; }
    public decimal OutstandingAmount { get; init; }
    public DateOnly? NextEmiDueDate { get; init; }
    public int PaidEmiCount { get; init; }
    public int OverdueEmiCount { get; init; }

    public DateTime? ClosedAt { get; init; }
    public LoanClosureType? ClosureType { get; init; }

    public List<EmiDto> Emis { get; init; } = [];
    public List<LoanStatusHistoryDto> StatusHistory { get; init; } = [];

    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Single EMI installment DTO.</summary>
public sealed class EmiDto
{
    public Guid Id { get; init; }
    public int InstallmentNumber { get; init; }
    public DateOnly DueDate { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal PrincipalComponent { get; init; }
    public decimal InterestComponent { get; init; }
    public decimal RemainingBalance { get; init; }
    public EmiStatus Status { get; init; }
    public decimal? PaidAmount { get; init; }
    public DateTime? PaidAt { get; init; }
    public decimal LateFee { get; init; }
}

/// <summary>Loan status history entry DTO.</summary>
public sealed class LoanStatusHistoryDto
{
    public LoanStatus FromStatus { get; init; }
    public LoanStatus ToStatus { get; init; }
    public string ChangedBy { get; init; } = string.Empty;
    public DateTime ChangedAt { get; init; }
    public string? Notes { get; init; }
}

/// <summary>Foreclosure quote returned before payment is made.</summary>
public sealed class ForeclosureQuoteDto
{
    public Guid LoanId { get; init; }
    public decimal OutstandingPrincipal { get; init; }
    public decimal AccruedInterest { get; init; }
    public decimal PrepaymentPenalty { get; init; }
    public decimal TotalOverdueFees { get; init; }
    public decimal TotalForeclosureAmount { get; init; }
    public DateTime QuoteGeneratedAt { get; init; }
    /// <summary>Quote is valid for 24 hours.</summary>
    public DateTime ValidUntil { get; init; }
}

/// <summary>Borrower dashboard summary.</summary>
public sealed class DashboardSummaryDto
{
    public KycStatusSummary KycStatus { get; init; } = new();
    public ActiveLoansSummary ActiveLoans { get; init; } = new();
    public NextEmiSummary? NextEmi { get; init; }
    public OverdueSummary Overdue { get; init; } = new();
    public List<LoanApplicationSummaryDto> RecentApplications { get; init; } = [];
}

public sealed class KycStatusSummary
{
    public KycStatus Status { get; init; }
    public string? RejectionReason { get; init; }
}

public sealed class ActiveLoansSummary
{
    public int Count { get; init; }
    public decimal TotalOutstanding { get; init; }
}

public sealed class NextEmiSummary
{
    public Guid LoanId { get; init; }
    public string LoanNumber { get; init; } = string.Empty;
    public DateOnly DueDate { get; init; }
    public decimal Amount { get; init; }
}

public sealed class OverdueSummary
{
    public int EmiCount { get; init; }
    public decimal TotalAmount { get; init; }
}

// ── Request Types ─────────────────────────────────────────────────────────────

/// <summary>Request to mark a loan as disbursed (admin).</summary>
public sealed class MarkLoanDisbursedRequest
{
    public string? DisbursementTransactionId { get; init; }
    public DateTime? DisbursedAt { get; init; }
}
