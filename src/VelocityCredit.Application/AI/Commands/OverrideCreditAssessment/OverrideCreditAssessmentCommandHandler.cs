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
        // Use tracked query so EF persists mutations on SaveChangesAsync
        var assessment = await _unitOfWork.CreditAssessments
            .GetByIdForUpdateAsync(request.AssessmentId, cancellationToken);

        if (assessment is null)
            return Result.Failure($"Credit assessment {request.AssessmentId} not found.");

        if (string.IsNullOrWhiteSpace(request.OverrideReason) || request.OverrideReason.Length < 20)
            return Result.Failure("Override reason must be at least 20 characters.");

        var adminIdStr = _currentUser.UserId;
        if (string.IsNullOrEmpty(adminIdStr) || !Guid.TryParse(adminIdStr, out var adminId))
            return Result.Failure("Unable to identify current admin user.");

        _logger.LogInformation(
            "Admin {AdminId} overriding assessment {Id} with reason: {Reason}",
            adminId, request.AssessmentId, request.OverrideReason);

        assessment.ApplyAdminOverride(adminId, request.OverrideReason);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
