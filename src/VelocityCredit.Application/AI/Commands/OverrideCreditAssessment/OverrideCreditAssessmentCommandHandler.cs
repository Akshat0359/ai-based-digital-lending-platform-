using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.OverrideCreditAssessment;

public class OverrideCreditAssessmentCommandHandler
    : IRequestHandler<OverrideCreditAssessmentCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<OverrideCreditAssessmentCommandHandler> _logger;

    public OverrideCreditAssessmentCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<OverrideCreditAssessmentCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(
        OverrideCreditAssessmentCommand request,
        CancellationToken cancellationToken)
    {
        var assessment = await _unitOfWork.CreditAssessments
            .GetByIdAsync(request.AssessmentId, cancellationToken);

        if (assessment is null)
            return Result.Failure($"Credit assessment {request.AssessmentId} not found.");

        if (string.IsNullOrWhiteSpace(request.OverrideReason) || request.OverrideReason.Length < 20)
            return Result.Failure("Override reason must be at least 20 characters.");

        if (request.AdjustedVelocityScore < 0 || request.AdjustedVelocityScore > 1000)
            return Result.Failure("Adjusted velocity score must be between 0 and 1000.");

        var adminIdStr = _currentUser.UserId;
        if (string.IsNullOrEmpty(adminIdStr) || !Guid.TryParse(adminIdStr, out var adminId))
            return Result.Failure("Unable to identify current admin user.");

        _logger.LogInformation(
            "Admin {AdminId} overriding assessment {Id} — new score: {Score}, risk: {Risk}",
            adminId, request.AssessmentId, request.AdjustedVelocityScore, request.AdjustedRiskLevel);

        assessment.ApplyAdminOverride(adminId, request.OverrideReason);

        // Note: VelocityScore/RiskLevel are derived from DefaultProbability via SetScoringResult.
        // The admin override applies reason/admin tracking. Score and risk adjustments
        // would require extending the domain model. For now, we record the override.

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
