using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Handler for <see cref="AssignApplicationToReviewerCommand"/>. Looks up the
/// reviewer, updates <c>LoanApplication.ReviewedBy</c>, and transitions a
/// Submitted application to UnderReview via the domain
/// <c>PickUpForReview</c> method.
/// </summary>
public sealed class AssignApplicationToReviewerCommandHandler
    : IRequestHandler<AssignApplicationToReviewerCommand, Result<Guid>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AssignApplicationToReviewerCommandHandler> _logger;

    public AssignApplicationToReviewerCommandHandler(
        IUnitOfWork unitOfWork,
        ILogger<AssignApplicationToReviewerCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        AssignApplicationToReviewerCommand request, CancellationToken cancellationToken)
    {
        if (request.ApplicationId == Guid.Empty)
        {
            return Result<Guid>.Failure("ApplicationId is required.");
        }

        if (request.ReviewerAdminUserId == Guid.Empty)
        {
            return Result<Guid>.Failure("ReviewerAdminUserId is required.");
        }

        var reviewer = await _unitOfWork.Users.GetByIdAsync(
            request.ReviewerAdminUserId, cancellationToken);
        if (reviewer is null)
        {
            return Result<Guid>.Failure(
                $"Reviewer admin user {request.ReviewerAdminUserId} not found.");
        }

        var application = await _unitOfWork.LoanApplications
            .GetByIdAsync(request.ApplicationId, cancellationToken);
        if (application is null)
        {
            return Result<Guid>.Failure(
                $"Application {request.ApplicationId} not found.");
        }

        if (application.Status != ApplicationStatus.Submitted
            && application.Status != ApplicationStatus.UnderReview)
        {
            return Result<Guid>.Failure(
                $"Application is in status '{application.Status}'. Only Submitted or UnderReview applications can be assigned.");
        }

        var reviewerId = request.ReviewerAdminUserId.ToString();
        var originalRowVersion = application.RowVersion;

        try
        {
            if (application.Status == ApplicationStatus.Submitted)
            {
                var from = application.Status;
                application.PickUpForReview(reviewerId);

                await _unitOfWork.ApplicationStatusHistory.AddAsync(
                    Domain.Entities.Lending.ApplicationStatusHistory.Create(
                        application.Id,
                        from,
                        application.Status,
                        reviewerId,
                        "Assigned to reviewer"),
                    cancellationToken);
            }
            else
            {
                // Already UnderReview: just reassign.
                application.ReviewedBy = reviewerId;
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result<Guid>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, originalRowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Application {ApplicationId} assigned to reviewer {ReviewerId}",
            application.Id, request.ReviewerAdminUserId);

        return Result<Guid>.Success(application.Id);
    }
}
