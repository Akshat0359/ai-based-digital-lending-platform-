using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Lending;

// ── DTOs ─────────────────────────────────────────────────────────────────────

/// <summary>Loan application summary for list views.</summary>
public sealed class LoanApplicationSummaryDto
{
    public Guid Id { get; init; }
    public string ApplicationNumber { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public LoanProductType ProductType { get; init; }
    public decimal RequestedAmount { get; init; }
    public int RequestedTenureMonths { get; init; }
    public ApplicationStatus Status { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? SubmittedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
}

/// <summary>Full loan application detail including documents and guarantors.</summary>
public class LoanApplicationDetailDto
{
    public Guid Id { get; init; }
    public string ApplicationNumber { get; init; } = string.Empty;
    public Guid BorrowerId { get; init; }
    public string BorrowerName { get; init; } = string.Empty;
    public Guid LoanProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public LoanProductType ProductType { get; init; }

    public decimal RequestedAmount { get; init; }
    public int RequestedTenureMonths { get; init; }
    public string Purpose { get; init; } = string.Empty;

    public ApplicationStatus Status { get; init; }
    public int CurrentStep { get; init; }
    public string? PersonalInfoJson { get; init; }
    public string? FinancialInfoJson { get; init; }

    public DateTime CreatedAtUtc { get; init; }
    public DateTime? SubmittedAt { get; init; }
    public string? ReviewedBy { get; init; }
    public DateTime? ReviewedAt { get; init; }
    public string? ReviewNotes { get; init; }
    public string? ApprovalConditions { get; init; }

    public decimal? ApprovedAmount { get; init; }
    public int? ApprovedTenureMonths { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public string? RejectionReason { get; init; }
    public string? CancellationReason { get; init; }

    public List<DocumentDto> Documents { get; init; } = [];
    public List<GuarantorDto> Guarantors { get; init; } = [];

    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Admin-facing application detail with full borrower and KYC info.</summary>
public sealed class AdminApplicationDetailDto : LoanApplicationDetailDto
{
    public BorrowerProfileDto? Borrower { get; init; }
    public decimal DtiRatio { get; init; }
    public decimal ProposedEmi { get; init; }
    public Guid? CreditAssessmentId { get; set; }
    public int? VelocityScore { get; set; }
    public string? RiskLevel { get; set; }
    public decimal? DefaultProbability { get; set; }
}

// ── Supporting DTOs ───────────────────────────────────────────────────────────

/// <summary>Document metadata DTO.</summary>
public sealed class DocumentDto
{
    public Guid Id { get; init; }
    public DocumentType DocumentType { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public DocumentVerificationStatus VerificationStatus { get; init; }
    public string? RejectionReason { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

/// <summary>Guarantor DTO.</summary>
public sealed class GuarantorDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Relationship { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PanNumber { get; init; }
    public EmploymentType? EmploymentType { get; init; }
    public decimal? MonthlyIncome { get; init; }
}

// ── Request Types ─────────────────────────────────────────────────────────────

/// <summary>Request to create a new loan application (step 0 — choose product).</summary>
public sealed class CreateLoanApplicationRequest
{
    public Guid LoanProductId { get; init; }
    public decimal RequestedAmount { get; init; }
    public int RequestedTenureMonths { get; init; }
    public string Purpose { get; init; } = string.Empty;
}

/// <summary>Request to auto-save a wizard step.</summary>
public sealed class UpdateApplicationStepRequest
{
    public int StepNumber { get; init; }
    public string StepData { get; init; } = string.Empty;
}

/// <summary>Admin review decision request.</summary>
public sealed class ReviewApplicationRequest
{
    public bool Approve { get; init; }
    public string? Notes { get; init; }
    public string? RejectionReason { get; init; }
    public decimal? ApprovedAmount { get; init; }
    public int? ApprovedTenureMonths { get; init; }
    public string? ApprovalConditions { get; init; }
}

/// <summary>Request to cancel an application.</summary>
public sealed class CancelApplicationRequest
{
    public string? CancellationReason { get; init; }
}

/// <summary>Request to add a guarantor to a draft application.</summary>
public sealed class AddGuarantorRequest
{
    public string Name { get; init; } = string.Empty;
    public string Relationship { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PanNumber { get; init; }
    public EmploymentType? EmploymentType { get; init; }
    public decimal? MonthlyIncome { get; init; }
}

/// <summary>Request body for admin document rejection.</summary>
public sealed class RejectDocumentRequest
{
    public string RejectionReason { get; init; } = string.Empty;
}
