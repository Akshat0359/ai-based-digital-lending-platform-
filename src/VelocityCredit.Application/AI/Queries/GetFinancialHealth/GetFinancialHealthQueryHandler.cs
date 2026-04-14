using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.AI.Queries.GetFinancialHealth;

public class GetFinancialHealthQueryHandler
    : BaseCommandHandler,
      IRequestHandler<GetFinancialHealthQuery, Result<FinancialHealthResponseDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFinancialHealthService _healthService;

    public GetFinancialHealthQueryHandler(
        IUnitOfWork unitOfWork,
        IFinancialHealthService healthService,
        ICurrentUser currentUser,
        ILogger<GetFinancialHealthQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _healthService = healthService;
    }

    public async Task<Result<FinancialHealthResponseDto>> Handle(
        GetFinancialHealthQuery request,
        CancellationToken cancellationToken)
    {
        // Authenticate and resolve borrower
        var userId = GetCurrentUserId("get financial health");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != request.BorrowerId)
            return Result<FinancialHealthResponseDto>.Failure("Borrower not found.");

        // 1. Check for cached assessment (< 7 days old)
        var existing = await _unitOfWork.FinancialHealthAssessments
            .GetLatestByBorrowerIdAsync(request.BorrowerId, cancellationToken);

        if (existing is not null &&
            existing.AssessedAt > DateTimeOffset.UtcNow.AddDays(-7))
        {
            return Result<FinancialHealthResponseDto>.Success(MapToResponse(existing));
        }

        // 2. Build features
        var dtiRatio = borrower.MonthlyIncome == 0
            ? 1.0f
            : (float)(borrower.ExistingEmiAmount / borrower.MonthlyIncome);

        var features = new FinancialHealthFeatures(
            CreditUtilization: 0.3f,
            Age: borrower.GetAge(),
            DebtToIncomeRatio: dtiRatio,
            MonthlyIncome: (float)borrower.MonthlyIncome,
            OpenCreditLines: 0,
            RealEstateLoans: 0,
            Dependents: 0,
            PastDue30_59: 0,
            PastDue60_89: 0,
            PastDue90Plus: 0);

        // 4. Call ML service
        var result = await _healthService.ClassifyHealthAsync(features, cancellationToken);

        // 5. Create assessment entity
        var assessment = new FinancialHealthAssessment
        {
            BorrowerId = request.BorrowerId,
            Recommendations = JsonSerializer.Serialize(result.Recommendations),
            ModelVersion = "financial_health_v3",
            ThresholdsUsed = JsonSerializer.Serialize(new { HealthyMax = 0.10, AtRiskMax = 0.50 }),
            AssessedAt = DateTimeOffset.UtcNow
        };
        assessment.SetHealthResult((decimal)result.DelinquencyProbability);

        // 6. Persist
        await _unitOfWork.FinancialHealthAssessments.AddAsync(assessment, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<FinancialHealthResponseDto>.Success(MapToResponse(assessment));
    }

    private static FinancialHealthResponseDto MapToResponse(FinancialHealthAssessment a)
    {
        List<string> recommendations;
        try { recommendations = JsonSerializer.Deserialize<List<string>>(a.Recommendations) ?? []; }
        catch { recommendations = []; }

        List<RiskFactorDto> riskFactors;
        try { riskFactors = JsonSerializer.Deserialize<List<RiskFactorDto>>(a.TopRiskFactors) ?? []; }
        catch { riskFactors = []; }

        ThresholdsDto thresholds;
        try { thresholds = JsonSerializer.Deserialize<ThresholdsDto>(a.ThresholdsUsed) ?? new(); }
        catch { thresholds = new(); }

        return new FinancialHealthResponseDto
        {
            BorrowerId = a.BorrowerId,
            HealthCategory = a.HealthCategory.ToString(),
            HealthScore = a.HealthScore,
            DelinquencyProbability = (float)a.DefaultProbability,
            Recommendations = recommendations,
            TopRiskFactors = riskFactors,
            AssessedAt = a.AssessedAt,
            ModelVersion = a.ModelVersion,
            ThresholdsUsed = thresholds
        };
    }
}
