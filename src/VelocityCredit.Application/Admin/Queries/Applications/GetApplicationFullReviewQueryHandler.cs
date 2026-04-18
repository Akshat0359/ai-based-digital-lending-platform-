using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.Admin.Queries.Applications;

/// <summary>
/// Handler for <see cref="GetApplicationFullReviewQuery"/>. Aggregates the
/// loan application, borrower, documents, status history, credit assessment,
/// and financial statement data the review UI needs. Missing sources
/// (credit assessment not yet generated, financial statement not uploaded)
/// are populated as nulls / empty collections — see
/// <c>docs/readiness/04_ADMIN_TODO_HANDLERS.md</c> section 3.
/// </summary>
public sealed class GetApplicationFullReviewQueryHandler
    : IRequestHandler<GetApplicationFullReviewQuery, Result<ApplicationReviewDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetApplicationFullReviewQueryHandler> _logger;

    public GetApplicationFullReviewQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetApplicationFullReviewQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<ApplicationReviewDto>> Handle(
        GetApplicationFullReviewQuery request, CancellationToken cancellationToken)
    {
        if (request.ApplicationId == Guid.Empty)
        {
            return Result<ApplicationReviewDto>.Failure("ApplicationId is required.");
        }

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);
        if (application is null)
        {
            return Result<ApplicationReviewDto>.Failure(
                $"Application {request.ApplicationId} not found.");
        }

        var borrower = application.Borrower
            ?? await _unitOfWork.Borrowers.GetByIdAsync(application.BorrowerId, cancellationToken);

        var statusHistory = await _unitOfWork.ApplicationStatusHistory
            .GetByApplicationIdAsync(application.Id, cancellationToken);

        var creditAssessment = application.CreditAssessmentId.HasValue
            ? await _unitOfWork.CreditAssessments.GetByLoanApplicationIdAsync(
                application.Id, cancellationToken)
            : null;

        var financialStatement = borrower is not null
            ? (await _unitOfWork.FinancialStatements.GetByBorrowerIdAsync(
                borrower.Id, cancellationToken))
                .OrderByDescending(f => f.GeneratedAt)
                .FirstOrDefault()
            : null;

        var dto = new ApplicationReviewDto
        {
            Application = new ApplicationDetailsDto
            {
                ApplicationId = application.Id,
                LoanProductName = application.LoanProduct?.Name ?? "Unknown",
                RequestedAmount = application.RequestedAmount,
                TenureMonths = application.RequestedTenureMonths,
                ProposedEmi = creditAssessment?.ProposedEmi,
                InterestRate = application.LoanProduct?.InterestRatePerAnnum,
                SubmittedAt = application.SubmittedAt ?? application.CreatedAtUtc,
                CurrentStatus = application.Status,
            },
            Applicant = MapApplicant(borrower),
            Financial = MapFinancial(borrower, financialStatement),
            AiAssessment = MapAssessment(creditAssessment),
            Documents = application.Documents
                .Select(d => new ApplicationDocumentDto
                {
                    Id = d.Id,
                    DocumentType = d.DocumentType.ToString(),
                    Status = d.VerificationStatus,
                    UploadedAt = d.CreatedAtUtc,
                    VerifiedAt = d.VerifiedAt,
                    VerifiedBy = d.VerifiedBy,
                    RejectionReason = d.RejectionReason,
                })
                .ToList(),
            StatusHistory = statusHistory
                .OrderBy(h => h.ChangedAt)
                .Select(h => new StatusHistoryEntryDto
                {
                    FromStatus = h.FromStatus,
                    ToStatus = h.ToStatus,
                    ChangedBy = h.ChangedBy,
                    ChangedAt = h.ChangedAt,
                    Notes = h.Notes,
                })
                .ToList(),
            AssignedTo = string.IsNullOrWhiteSpace(application.ReviewedBy)
                ? null
                : new ReviewerAssignmentDto
                {
                    AdminUserId = Guid.TryParse(application.ReviewedBy, out var rid) ? rid : null,
                    AdminUserName = application.ReviewedBy,
                    AssignedAt = application.ReviewedAt,
                },
        };

        _logger.LogDebug("Composed full review for application {Id}", application.Id);
        return Result<ApplicationReviewDto>.Success(dto);
    }

    private static ApplicantInfoDto MapApplicant(Borrower? borrower)
    {
        if (borrower is null)
        {
            return new ApplicantInfoDto
            {
                FullName = string.Empty,
                Email = string.Empty,
                Phone = string.Empty,
            };
        }

        return new ApplicantInfoDto
        {
            BorrowerId = borrower.Id,
            FullName = $"{borrower.FirstName} {borrower.LastName}".Trim(),
            Email = borrower.Email,
            Phone = borrower.PhoneNumber,
            PanNumber = borrower.PanNumber,
            KycStatus = borrower.KycStatus,
            KycDocuments = [],
            RegisteredAt = borrower.CreatedAtUtc,
        };
    }

    private static FinancialInfoDto MapFinancial(
        Borrower? borrower, Domain.Entities.Analytics.FinancialStatement? statement)
    {
        FinancialStatementSummaryDto? summary = null;
        if (statement is not null)
        {
            summary = new FinancialStatementSummaryDto
            {
                TotalIncome = statement.TotalIncome,
                TotalExpenses = statement.TotalExpenses,
                NetSavings = statement.NetSavings,
                SavingsRate = statement.SavingsRate,
            };
        }

        decimal? dti = null;
        if (borrower is not null && borrower.MonthlyIncome > 0)
        {
            dti = Math.Round(borrower.ExistingEmiAmount / borrower.MonthlyIncome, 4);
        }

        return new FinancialInfoDto
        {
            FinancialStatement = summary,
            BankStatementUploaded = statement is not null,
            DeclaredMonthlyIncome = borrower?.MonthlyIncome,
            VerifiedMonthlyIncome = statement?.AverageMonthlyIncome,
            DebtToIncomeRatio = dti,
        };
    }

    private static AiAssessmentDto MapAssessment(Domain.Entities.AI.CreditAssessment? assessment)
    {
        if (assessment is null)
        {
            return new AiAssessmentDto();
        }

        var riskFactors = SafeParseStringArray(assessment.RiskFactors);
        var suggestions = SafeParseStringArray(assessment.ImprovementSuggestions);

        return new AiAssessmentDto
        {
            CreditAssessment = new CreditAssessmentSummaryDto
            {
                Id = assessment.Id,
                VelocityScore = assessment.VelocityScore,
                RiskLevel = assessment.RiskLevel,
            },
            VelocityScore = assessment.VelocityScore,
            RiskLevel = assessment.RiskLevel,
            RiskFactors = riskFactors,
            ImprovementSuggestions = suggestions,
            PredictedDefaultProbability = assessment.DefaultProbability,
            AssessedAt = assessment.AssessedAt.UtcDateTime,
        };
    }

    private static List<string> SafeParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
