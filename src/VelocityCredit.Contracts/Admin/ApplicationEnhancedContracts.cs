using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Application queue item for the admin review queue listing.
/// </summary>
public record ApplicationQueueItemDto
{
    /// <summary>Application identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Identifier of the borrower who submitted the application.</summary>
    public Guid BorrowerId { get; init; }

    /// <summary>Full name of the borrower.</summary>
    public string BorrowerName { get; init; } = null!;

    /// <summary>Email address of the borrower.</summary>
    public string BorrowerEmail { get; init; } = null!;

    /// <summary>Name of the loan product applied for.</summary>
    public string LoanProductName { get; init; } = null!;

    /// <summary>Amount requested by the borrower.</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>Requested loan tenure in months.</summary>
    public int TenureMonths { get; init; }

    /// <summary>Current application status.</summary>
    public ApplicationStatus Status { get; init; }

    /// <summary>AI-assessed risk level, if available.</summary>
    public RiskLevel? RiskLevel { get; init; }

    /// <summary>AI-generated velocity score, if available.</summary>
    public decimal? VelocityScore { get; init; }

    /// <summary>Timestamp when the application was submitted.</summary>
    public DateTime SubmittedAt { get; init; }

    /// <summary>Identifier of the admin reviewer assigned to this application.</summary>
    public Guid? AssignedToAdminId { get; init; }

    /// <summary>Name of the assigned admin reviewer.</summary>
    public string? AssignedToAdminName { get; init; }

    /// <summary>Timestamp when the application was assigned for review.</summary>
    public DateTime? AssignedAt { get; init; }

    /// <summary>Number of days since the application was submitted.</summary>
    public int DaysSinceSubmission { get; init; }
}

/// <summary>
/// Complete application review data including applicant, financial, AI, and document details.
/// </summary>
public record ApplicationReviewDto
{
    /// <summary>Applicant personal and KYC information.</summary>
    public ApplicantInfoDto Applicant { get; init; } = null!;

    /// <summary>Financial information and income details.</summary>
    public FinancialInfoDto Financial { get; init; } = null!;

    /// <summary>AI credit assessment and risk analysis.</summary>
    public AiAssessmentDto AiAssessment { get; init; } = null!;

    /// <summary>Loan application details.</summary>
    public ApplicationDetailsDto Application { get; init; } = null!;

    /// <summary>Documents uploaded with this application.</summary>
    public List<ApplicationDocumentDto> Documents { get; init; } = [];

    /// <summary>History of status changes for this application.</summary>
    public List<StatusHistoryEntryDto> StatusHistory { get; init; } = [];

    /// <summary>Current reviewer assignment, if any.</summary>
    public ReviewerAssignmentDto? AssignedTo { get; init; }
}

/// <summary>
/// Applicant personal and KYC information for admin review.
/// </summary>
public record ApplicantInfoDto
{
    /// <summary>Borrower identifier.</summary>
    public Guid BorrowerId { get; init; }

    /// <summary>Full name of the applicant.</summary>
    public string FullName { get; init; } = null!;

    /// <summary>Email address of the applicant.</summary>
    public string Email { get; init; } = null!;

    /// <summary>Phone number of the applicant.</summary>
    public string Phone { get; init; } = null!;

    /// <summary>PAN number, if provided.</summary>
    public string? PanNumber { get; init; }

    /// <summary>Current KYC verification status.</summary>
    public KycStatus KycStatus { get; init; }

    /// <summary>Summary of KYC documents submitted.</summary>
    public List<KycDocumentSummaryDto> KycDocuments { get; init; } = [];

    /// <summary>Timestamp when the applicant registered.</summary>
    public DateTime RegisteredAt { get; init; }
}

/// <summary>
/// Summary of a single KYC document.
/// </summary>
public record KycDocumentSummaryDto
{
    /// <summary>Document identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Type of the KYC document (e.g., "Aadhaar", "PAN").</summary>
    public string DocumentType { get; init; } = null!;

    /// <summary>Verification status of the document.</summary>
    public DocumentVerificationStatus Status { get; init; }
}

/// <summary>
/// Financial information and income details for admin review.
/// </summary>
public record FinancialInfoDto
{
    /// <summary>Summary of the applicant's financial statement, if available.</summary>
    public FinancialStatementSummaryDto? FinancialStatement { get; init; }

    /// <summary>Whether a bank statement has been uploaded.</summary>
    public bool BankStatementUploaded { get; init; }

    /// <summary>Monthly income as declared by the applicant.</summary>
    public decimal? DeclaredMonthlyIncome { get; init; }

    /// <summary>Monthly income as verified from documents.</summary>
    public decimal? VerifiedMonthlyIncome { get; init; }

    /// <summary>Debt-to-income ratio, if calculated.</summary>
    public decimal? DebtToIncomeRatio { get; init; }
}

/// <summary>
/// Summary of the applicant's financial statement.
/// </summary>
public record FinancialStatementSummaryDto
{
    /// <summary>Total income from the financial statement.</summary>
    public decimal TotalIncome { get; init; }

    /// <summary>Total expenses from the financial statement.</summary>
    public decimal TotalExpenses { get; init; }

    /// <summary>Net savings (income minus expenses).</summary>
    public decimal NetSavings { get; init; }

    /// <summary>Savings rate as a percentage of income.</summary>
    public decimal SavingsRate { get; init; }
}

/// <summary>
/// AI-generated credit assessment and risk analysis.
/// </summary>
public record AiAssessmentDto
{
    /// <summary>Summary of the AI credit assessment, if available.</summary>
    public CreditAssessmentSummaryDto? CreditAssessment { get; init; }

    /// <summary>Velocity score assigned by the AI model.</summary>
    public decimal? VelocityScore { get; init; }

    /// <summary>Risk level determined by the AI model.</summary>
    public RiskLevel? RiskLevel { get; init; }

    /// <summary>Key risk factors identified by the AI model.</summary>
    public List<string> RiskFactors { get; init; } = [];

    /// <summary>Suggestions for the applicant to improve their score.</summary>
    public List<string> ImprovementSuggestions { get; init; } = [];

    /// <summary>Predicted probability of default.</summary>
    public decimal? PredictedDefaultProbability { get; init; }

    /// <summary>Timestamp when the assessment was performed.</summary>
    public DateTime? AssessedAt { get; init; }
}

/// <summary>
/// Summary of an AI credit assessment.
/// </summary>
public record CreditAssessmentSummaryDto
{
    /// <summary>Assessment identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Velocity score from the assessment.</summary>
    public decimal VelocityScore { get; init; }

    /// <summary>Risk level from the assessment.</summary>
    public RiskLevel RiskLevel { get; init; }
}

/// <summary>
/// Loan application details for admin review.
/// </summary>
public record ApplicationDetailsDto
{
    /// <summary>Application identifier.</summary>
    public Guid ApplicationId { get; init; }

    /// <summary>Name of the loan product applied for.</summary>
    public string LoanProductName { get; init; } = null!;

    /// <summary>Amount requested by the borrower.</summary>
    public decimal RequestedAmount { get; init; }

    /// <summary>Requested loan tenure in months.</summary>
    public int TenureMonths { get; init; }

    /// <summary>Proposed EMI amount, if calculated.</summary>
    public decimal? ProposedEmi { get; init; }

    /// <summary>Proposed interest rate, if determined.</summary>
    public decimal? InterestRate { get; init; }

    /// <summary>Timestamp when the application was submitted.</summary>
    public DateTime SubmittedAt { get; init; }

    /// <summary>Current status of the application.</summary>
    public ApplicationStatus CurrentStatus { get; init; }
}

/// <summary>
/// Document attached to a loan application.
/// </summary>
public record ApplicationDocumentDto
{
    /// <summary>Document identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Type of the document (e.g., "SalarySlip", "BankStatement").</summary>
    public string DocumentType { get; init; } = null!;

    /// <summary>Verification status of the document.</summary>
    public DocumentVerificationStatus Status { get; init; }

    /// <summary>Timestamp when the document was uploaded.</summary>
    public DateTime UploadedAt { get; init; }

    /// <summary>Timestamp when the document was verified, if applicable.</summary>
    public DateTime? VerifiedAt { get; init; }

    /// <summary>Admin who verified the document.</summary>
    public string? VerifiedBy { get; init; }

    /// <summary>Reason for rejection, if the document was rejected.</summary>
    public string? RejectionReason { get; init; }
}

/// <summary>
/// Entry in the application status change history.
/// </summary>
public record StatusHistoryEntryDto
{
    /// <summary>Previous status before the change.</summary>
    public ApplicationStatus FromStatus { get; init; }

    /// <summary>New status after the change.</summary>
    public ApplicationStatus ToStatus { get; init; }

    /// <summary>User who triggered the status change.</summary>
    public string ChangedBy { get; init; } = null!;

    /// <summary>Timestamp when the status was changed.</summary>
    public DateTime ChangedAt { get; init; }

    /// <summary>Optional notes about the status change.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Current reviewer assignment for an application.
/// </summary>
public record ReviewerAssignmentDto
{
    /// <summary>Identifier of the assigned admin user.</summary>
    public Guid? AdminUserId { get; init; }

    /// <summary>Display name of the assigned admin user.</summary>
    public string? AdminUserName { get; init; }

    /// <summary>Timestamp when the assignment was made.</summary>
    public DateTime? AssignedAt { get; init; }
}


