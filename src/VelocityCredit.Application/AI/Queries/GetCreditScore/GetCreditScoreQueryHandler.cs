using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.AI.Services;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.ValueObjects;
using LendingEntities = VelocityCredit.Domain.Entities.Lending;

namespace VelocityCredit.Application.AI.Queries.GetCreditScore;

public class GetCreditScoreQueryHandler
    : BaseCommandHandler, IRequestHandler<GetCreditScoreQuery, Result<CreditScoreResponseDto>>
{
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

        // 2. Validate CIBIL score
        if (borrower.CibilScore is null)
            return Result<CreditScoreResponseDto>.Failure(
                "CIBIL score is not available. Please complete bureau check first.");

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

        var features = new CreditScoringFeatures(
            MonthlyIncome: borrower.MonthlyIncome,
            EmploymentTenureYears: 0,
            DtiRatio: dtiRatio,
            Age: borrower.GetAge(),
            HasExistingEmi: borrower.ExistingEmiAmount > 0,
            TimesPastDue30: 0,
            TimesPastDue60: 0,
            TimesDelinquent: 0,
            ActiveTradeLines: 0,
            TotalTradeLines: 0,
            UnsecuredTradeLines: 0,
            SecuredTradeLines: 0,
            CreditProductTypeCount: 0,
            TotalEnquiries: 0,
            EducationLevel: 2,
            MaritalStatus: 0,
            Gender: 0);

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
}
