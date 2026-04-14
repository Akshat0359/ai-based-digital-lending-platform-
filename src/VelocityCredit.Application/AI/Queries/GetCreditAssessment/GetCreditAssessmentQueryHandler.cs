using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Domain.Entities.AI;

namespace VelocityCredit.Application.AI.Queries.GetCreditAssessment;

public class GetCreditAssessmentQueryHandler
    : BaseCommandHandler, IRequestHandler<GetCreditAssessmentQuery, Result<CreditAssessmentDto?>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetCreditAssessmentQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetCreditAssessmentQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CreditAssessmentDto?>> Handle(
        GetCreditAssessmentQuery request,
        CancellationToken cancellationToken)
    {
        // Authenticate and resolve borrower for ownership check
        var userId = GetCurrentUserId("get credit assessment");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);

        CreditAssessment? assessment;

        if (request.LoanApplicationId.HasValue)
        {
            assessment = await _unitOfWork.CreditAssessments
                .GetByLoanApplicationIdAsync(request.LoanApplicationId.Value, cancellationToken);
        }
        else if (request.BorrowerId.HasValue)
        {
            assessment = await _unitOfWork.CreditAssessments
                .GetLatestByBorrowerIdAsync(request.BorrowerId.Value, cancellationToken);
        }
        else
        {
            return Result<CreditAssessmentDto?>.Failure(
                "Either BorrowerId or LoanApplicationId must be provided.");
        }

        if (assessment is null)
            return Result<CreditAssessmentDto?>.Success(null);

        // Validate ownership — the assessment's borrower must belong to the current user
        if (borrower is null || assessment.BorrowerId != borrower.Id)
            return Result<CreditAssessmentDto?>.Failure("Access denied.");

        var riskFactors = DeserializeJsonArray(assessment.RiskFactors);
        var suggestions = DeserializeJsonArray(assessment.ImprovementSuggestions);

        var dto = new CreditAssessmentDto
        {
            Id = assessment.Id,
            BorrowerId = assessment.BorrowerId,
            LoanApplicationId = assessment.LoanApplicationId,
            VelocityScore = assessment.VelocityScore,
            RiskLevel = assessment.RiskLevel.ToString(),
            DefaultProbability = assessment.DefaultProbability,
            RiskFactors = riskFactors,
            ImprovementSuggestions = suggestions,
            ApprovalProbability = assessment.ApprovalProbability,
            ModelVersion = assessment.ModelVersion,
            ModelName = assessment.ModelName,
            AssessedAt = assessment.AssessedAt,
            AssessedBySystem = assessment.AssessedBySystem
        };

        return Result<CreditAssessmentDto?>.Success(dto);
    }

    private static List<string> DeserializeJsonArray(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
