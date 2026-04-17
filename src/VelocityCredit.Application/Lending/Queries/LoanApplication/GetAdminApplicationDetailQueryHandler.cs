using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Retrieves the admin-facing full detail of a loan application, including borrower profile and DTI.</summary>
public class GetAdminApplicationDetailQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAdminApplicationDetailQuery, AdminApplicationDetailDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAdminApplicationDetailQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAdminApplicationDetailQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<AdminApplicationDetailDto?> Handle(
        GetAdminApplicationDetailQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get admin application detail"); // Ensures admin is authenticated

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return null;

        // Enrich the admin detail response with linked AI credit assessment
        // data so reviewers can make informed lending decisions in one view.
        var dto = application.ToAdminDetailDto();
        if (application.CreditAssessmentId is null)
            return dto;

        var assessment = await _unitOfWork.CreditAssessments
            .GetByIdAsync(application.CreditAssessmentId.Value, cancellationToken);

        if (assessment is null)
            return dto;

        dto.VelocityScore = assessment.VelocityScore;
        dto.RiskLevel = assessment.RiskLevel.ToString();
        dto.DefaultProbability = assessment.DefaultProbability;
        return dto;
    }
}
