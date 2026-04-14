using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.AI;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;

namespace VelocityCredit.Application.AI.Queries.GetLoanRecommendations;

public class GetLoanRecommendationsQueryHandler
    : BaseCommandHandler,
      IRequestHandler<GetLoanRecommendationsQuery, Result<LoanRecommendationResponseDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILoanRecommendationService _recommendationService;

    public GetLoanRecommendationsQueryHandler(
        IUnitOfWork unitOfWork,
        ILoanRecommendationService recommendationService,
        ICurrentUser currentUser,
        ILogger<GetLoanRecommendationsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _recommendationService = recommendationService;
    }

    public async Task<Result<LoanRecommendationResponseDto>> Handle(
        GetLoanRecommendationsQuery request,
        CancellationToken cancellationToken)
    {
        // Authenticate and resolve borrower
        var userId = GetCurrentUserId("get loan recommendations");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != request.BorrowerId)
            return Result<LoanRecommendationResponseDto>.Failure("Borrower not found.");

        // 1. Check for cached valid recommendations
        var existing = await _unitOfWork.LoanRecommendations
            .GetLatestByBorrowerIdAsync(request.BorrowerId, cancellationToken);

        if (existing is not null && existing.IsValid())
        {
            return Result<LoanRecommendationResponseDto>.Success(
                MapToResponse(existing));
        }

        // 2. Build features
        var dtiRatio = borrower.MonthlyIncome == 0
            ? 1.0f
            : (float)((borrower.ExistingEmiAmount) / borrower.MonthlyIncome);

        var features = new LoanRecommendationFeatures(
            CibilNormalized: borrower.CibilScore.HasValue
                ? borrower.CibilScore.Value / 900f : 0f,
            LogIncome: (float)Math.Log(1 + (double)borrower.MonthlyIncome),
            DtiRatio: dtiRatio,
            EmploymentType: (int)borrower.EmploymentType,
            LoanToIncome: 0f,
            InterestRate: 12f,
            GradeEncoded: 3f,
            HasExistingDebt: borrower.ExistingEmiAmount > 0 ? 1 : 0);

        // 4. Call ML service
        var result = await _recommendationService.RecommendAsync(
            features, cancellationToken);

        // 5. Create entity
        var items = result.Recommendations.Select(r => new RecommendationItemDto
        {
            ProductCode = r.ProductName,
            ProductName = r.ProductName,
            Probability = (decimal)r.Probability,
            IsEligible = true,
            Reasoning = $"Model probability: {r.Probability:P1}"
        }).ToList();

        var recommendation = LoanRecommendation.Create(
            borrowerId: request.BorrowerId,
            recommendationsJson: JsonSerializer.Serialize(items),
            modelVersion: "loan_recommendation_v1",
            modelName: "LightGBM Multi-class Classifier");

        // 6. Persist
        await _unitOfWork.LoanRecommendations.AddAsync(recommendation, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<LoanRecommendationResponseDto>.Success(
            MapToResponse(recommendation));
    }

    private static LoanRecommendationResponseDto MapToResponse(LoanRecommendation rec)
    {
        List<RecommendationItemDto> items;
        try
        {
            items = JsonSerializer.Deserialize<List<RecommendationItemDto>>(
                rec.Recommendations) ?? [];
        }
        catch
        {
            items = [];
        }

        return new LoanRecommendationResponseDto
        {
            BorrowerId = rec.BorrowerId,
            Recommendations = items,
            GeneratedAt = rec.GeneratedAt,
            ExpiresAt = rec.ExpiresAt
        };
    }
}
