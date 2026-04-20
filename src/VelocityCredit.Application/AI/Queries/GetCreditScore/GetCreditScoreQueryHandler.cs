using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Domain.ValueObjects;
using LendingEntities = VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.AI.Queries.GetCreditScore;

public class GetCreditScoreQueryHandler
    : BaseCommandHandler, IRequestHandler<GetCreditScoreQuery, Result<CreditScoreResponseDto>>
{
    /// <summary>
    /// Upper bound when paging the borrower's loans and loan applications for
    /// feature derivation. A real borrower is extremely unlikely to have more
    /// than a few dozen of either; this cap protects us from loading everything
    /// in pathological cases while avoiding a second repo method for the
    /// prototype.
    /// </summary>
    private const int LoanFetchPageSize = 500;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICreditScoringService _scoringService;
    private readonly IRiskFactorDeriver _riskFactorDeriver;

    public GetCreditScoreQueryHandler(
        IUnitOfWork unitOfWork,
        ICreditScoringService scoringService,
        IRiskFactorDeriver riskFactorDeriver,
        ICurrentUser currentUser,
        ILogger<GetCreditScoreQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _scoringService = scoringService;
        _riskFactorDeriver = riskFactorDeriver;
    }

    public async Task<Result<CreditScoreResponseDto>> Handle(
        GetCreditScoreQuery request,
        CancellationToken cancellationToken)
    {
        // 1. Authenticate and resolve borrower
        var userId = GetCurrentUserId("get credit score");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != request.BorrowerId)
            return Result<CreditScoreResponseDto>.Failure("Borrower not found.");

        // 2. Validate CIBIL score (+ staleness — bureau scores expire).
        //    We require a fully-populated provenance envelope (score +
        //    source + checked-at + expires-at). A row with a score but a
        //    null expiry is treated as stale: pre-bureau-migration
        //    borrowers carry that shape, and allowing them through would
        //    let AI assessments run on unboundedly old bureau data.
        if (borrower.CibilScore is null)
            return Result<CreditScoreResponseDto>.Failure(
                "CIBIL score is not available. Please run a bureau check first.");

        if (!borrower.HasValidBureauScore())
            return Result<CreditScoreResponseDto>.Failure(
                "Your CIBIL score has expired or is missing freshness metadata. Please re-run a bureau check to refresh it.");

        // 3. Load loan product
        var product = await _unitOfWork.LoanProducts.GetByIdAsync(
            request.LoanProductId, cancellationToken);
        if (product is null)
            return Result<CreditScoreResponseDto>.Failure("Loan product not found.");

        // 3b. Optionally validate and load loan application for linkage.
        LendingEntities.LoanApplication? linkedApplication = null;
        if (request.LoanApplicationId.HasValue)
        {
            linkedApplication = await _unitOfWork.LoanApplications
                .GetByIdAsync(request.LoanApplicationId.Value, cancellationToken);

            if (linkedApplication is null)
                return Result<CreditScoreResponseDto>.Failure("Loan application not found.");

            if (linkedApplication.BorrowerId != request.BorrowerId)
                return Result<CreditScoreResponseDto>.Failure(
                    "The provided loan application does not belong to the borrower.");

            if (linkedApplication.LoanProductId != request.LoanProductId)
                return Result<CreditScoreResponseDto>.Failure(
                    "The provided loan application does not match the selected loan product.");
        }

        // 4. Build features — DTI safe from divide-by-zero
        var dtiRatio = borrower.MonthlyIncome == 0
            ? 1.0m
            : (borrower.ExistingEmiAmount + request.ProposedEmi) / borrower.MonthlyIncome;

        // Derive historical credit-behaviour features from the borrower's loans
        // and applications already in our system. This closes the gap described
        // in `docs/readiness/06_AI_AND_CONFIGURATION.md §2.3` — the ONNX model
        // already accepts these features; we were previously sending zeros.
        var (loanList, totalLoans) = await _unitOfWork.Loans.GetByBorrowerIdAsync(
            request.BorrowerId,
            status: null,
            pageNumber: 1,
            pageSize: LoanFetchPageSize,
            cancellationToken);

        var loans = loanList as IReadOnlyCollection<LendingEntities.Loan>
                    ?? [.. loanList];

        var activeTradeLines = loans.Count(l => l.Status == LoanStatus.Active);
        var totalTradeLines = totalLoans;

        // NPA / write-off indicates a serious delinquency history.
        var timesDelinquent = loans.Count(l =>
            l.Status == LoanStatus.DefaultedNPA
            || l.Status == LoanStatus.WrittenOff);

        // Count recent credit enquiries from our own application history —
        // the notebook treats "total enquiries (last 90 days)" as the feature.
        var ninetyDaysAgo = DateTime.UtcNow.AddDays(-90);
        var (applicationsPage, _) = await _unitOfWork.LoanApplications.GetByBorrowerIdAsync(
            request.BorrowerId,
            status: null,
            pageNumber: 1,
            pageSize: LoanFetchPageSize,
            cancellationToken);
        var totalEnquiries = applicationsPage.Count(a => a.CreatedAtUtc >= ninetyDaysAgo);

        var features = new CreditScoringFeatures(
            MonthlyIncome: borrower.MonthlyIncome,
            EmploymentTenureYears: EstimateEmploymentTenureYears(borrower.EmploymentType),
            DtiRatio: dtiRatio,
            Age: borrower.GetAge(),
            HasExistingEmi: borrower.ExistingEmiAmount > 0,
            // Per-EMI past-due counts (30/60) require per-loan EMI scans that are
            // not worth the N+1 cost for the prototype. We surface defaulted loans
            // via TimesDelinquent and leave the 30/60-day buckets at 0.
            // See docs/readiness/06_AI_AND_CONFIGURATION.md §2.3 — these remaining
            // buckets are documented prototype placeholders.
            TimesPastDue30: 0,
            TimesPastDue60: 0,
            TimesDelinquent: timesDelinquent,
            ActiveTradeLines: activeTradeLines,
            TotalTradeLines: totalTradeLines,
            // Secured / unsecured split is not stored on Loan today — prototype
            // placeholder; model accepts them as features.
            UnsecuredTradeLines: 0,
            SecuredTradeLines: 0,
            CreditProductTypeCount: 0,
            TotalEnquiries: totalEnquiries,
            // Education / marital status are not on Borrower today — prototype
            // placeholders (documented in §2.3).
            EducationLevel: 2,
            MaritalStatus: 0,
            Gender: NormalizeGenderForModel(borrower.Gender));

        // 5. Call ML service
        var scoreResult = await _scoringService.PredictDefaultProbabilityAsync(
            features, cancellationToken);

        // 6. Create assessment entity
        var (riskFactors, suggestions) = _riskFactorDeriver.Derive(
            borrower, product, features, scoreResult, request.ProposedEmi);

        var assessment = new CreditAssessment
        {
            BorrowerId = request.BorrowerId,
            LoanProductId = request.LoanProductId,
            LoanApplicationId = request.LoanApplicationId,
            RequestedAmount = request.LoanAmount,
            RequestedTenureMonths = request.TenureMonths,
            ProposedEmi = request.ProposedEmi,
            RiskFactors = JsonSerializer.Serialize(riskFactors),
            ImprovementSuggestions = JsonSerializer.Serialize(suggestions),
            FeatureImportance = JsonSerializer.Serialize(scoreResult.FeatureImportance),
            ModelVersion = "credit_scoring_v1",
            ModelName = "LightGBM Binary Classifier",
            AssessedAt = DateTimeOffset.UtcNow,
            AssessedBySystem = true
        };
        assessment.SetScoringResult(scoreResult.DefaultProbability);

        // 7. Persist
        await _unitOfWork.CreditAssessments.AddAsync(assessment, cancellationToken);

        // 7b. Bridge AI ↔ Lending by storing the generated assessment id onto
        // the linked application when a loan-application context is supplied.
        if (linkedApplication is not null)
        {
            var originalRowVersion = linkedApplication.RowVersion;
            linkedApplication.CreditAssessmentId = assessment.Id;
            await _unitOfWork.LoanApplications.UpdateAsync(
                linkedApplication,
                originalRowVersion,
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<CreditScoreResponseDto>.Success(new CreditScoreResponseDto
        {
            AssessmentId = assessment.Id,
            VelocityScore = assessment.VelocityScore,
            RiskLevel = assessment.RiskLevel.ToString(),
            DefaultProbability = assessment.DefaultProbability,
            RiskFactors = [.. riskFactors],
            ImprovementSuggestions = [.. suggestions],
            ApprovalProbability = assessment.ApprovalProbability,
            ModelVersion = assessment.ModelVersion,
            AssessedAt = assessment.AssessedAt
        });
    }

    /// <summary>
    /// Rough employment-tenure proxy derived from <see cref="EmploymentType"/>.
    /// The borrower profile does not yet capture a precise tenure; these
    /// conservative anchors keep the ONNX <c>employment_stability</c> band
    /// roughly aligned with typical Indian lending assumptions and replace the
    /// previous hard-coded <c>0</c>. See §2.3 of the AI readiness doc.
    /// </summary>
    private static int EstimateEmploymentTenureYears(EmploymentType employmentType) =>
        employmentType switch
        {
            EmploymentType.Salaried => 3,
            EmploymentType.SelfEmployed => 3,
            EmploymentType.Business => 5,
            EmploymentType.Retired => 10,
            EmploymentType.Student => 0,
            EmploymentType.Unemployed => 0,
            _ => 0
        };

    /// <summary>
    /// Clamps <see cref="Gender"/> to the 0/1 domain the credit-scoring ONNX
    /// model was trained on (<c>gender_encoded</c>: 0=Male, 1=Female).
    /// <see cref="Gender.Other"/> is not present in the training distribution;
    /// we map it to <c>0</c> — the majority class — to avoid feeding an
    /// out-of-domain value that could destabilise model output for that user
    /// segment. Revisit once the model is re-trained on a richer label set.
    /// </summary>
    private static int NormalizeGenderForModel(Gender gender) => gender switch
    {
        Gender.Male => 0,
        Gender.Female => 1,
        _ => 0
    };
}
