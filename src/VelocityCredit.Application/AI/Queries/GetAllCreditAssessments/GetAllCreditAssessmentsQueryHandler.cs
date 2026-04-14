using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;
using VelocityCredit.Contracts.Common;

namespace VelocityCredit.Application.AI.Queries.GetAllCreditAssessments;

public class GetAllCreditAssessmentsQueryHandler
    : IRequestHandler<GetAllCreditAssessmentsQuery, Result<PagedResult<CreditAssessmentDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<GetAllCreditAssessmentsQueryHandler> _logger;

    public GetAllCreditAssessmentsQueryHandler(
        IUnitOfWork unitOfWork,
        ILogger<GetAllCreditAssessmentsQueryHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<PagedResult<CreditAssessmentDto>>> Handle(
        GetAllCreditAssessmentsQuery request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Admin retrieving all credit assessments (page {Page}, size {Size})",
            request.Page,
            request.PageSize);

        var (assessments, total) = await _unitOfWork.CreditAssessments
            .GetAllPagedAsync(request.Page, request.PageSize, cancellationToken);

        var dtos = assessments.Select(a => new CreditAssessmentDto
        {
            Id = a.Id,
            BorrowerId = a.BorrowerId,
            LoanApplicationId = a.LoanApplicationId,
            VelocityScore = a.VelocityScore,
            RiskLevel = a.RiskLevel.ToString(),
            DefaultProbability = a.DefaultProbability,
            ApprovalProbability = a.ApprovalProbability,
            ModelVersion = a.ModelVersion,
            ModelName = a.ModelName,
            AssessedAt = a.AssessedAt,
            AssessedBySystem = a.AssessedBySystem
        }).ToList();

        var result = PagedResult<CreditAssessmentDto>.Create(
            dtos, request.Page, request.PageSize, total);

        return Result<PagedResult<CreditAssessmentDto>>.Success(result);
    }
}
