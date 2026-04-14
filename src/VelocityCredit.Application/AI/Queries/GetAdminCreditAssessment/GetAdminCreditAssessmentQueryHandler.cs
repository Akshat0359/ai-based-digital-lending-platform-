using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAdminCreditAssessment;

public class GetAdminCreditAssessmentQueryHandler
    : IRequestHandler<GetAdminCreditAssessmentQuery, Result<CreditAssessmentDto?>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetAdminCreditAssessmentQueryHandler> _logger;

    public GetAdminCreditAssessmentQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetAdminCreditAssessmentQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<CreditAssessmentDto?>> Handle(
        GetAdminCreditAssessmentQuery request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Admin retrieving credit assessment {Id}", request.AssessmentId);

        var assessment = await _unitOfWork.CreditAssessments
            .GetByIdAsync(request.AssessmentId, cancellationToken);

        if (assessment is null)
            return Result<CreditAssessmentDto?>.Success(null);

        var riskFactors = DeserializeJsonArray(assessment.RiskFactors);
        var suggestions = DeserializeJsonArray(assessment.ImprovementSuggestions);

        return Result<CreditAssessmentDto?>.Success(new CreditAssessmentDto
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
        });
    }

    private List<string> DeserializeJsonArray(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to deserialize JSON array for admin credit assessment view: {Json}",
                json.Length > 200 ? json[..200] + "…" : json);
            return [];
        }
    }
}
