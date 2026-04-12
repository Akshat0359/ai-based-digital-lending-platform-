using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Handles admin approve/reject decision on an application under review.</summary>
public class ReviewApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<ReviewApplicationCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ReviewApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ReviewApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        ReviewApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("review application").ToString();

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<LoanApplicationDetailDto>.Failure("Application not found.");

        try
        {
            if (request.Approve)
            {
                // Validate approved amount is within product bounds (if overriding)
                if (request.ApprovedAmount.HasValue && application.LoanProduct is not null)
                {
                    if (!application.LoanProduct.ValidateAmount(request.ApprovedAmount.Value))
                        return Result<LoanApplicationDetailDto>.Failure(
                            $"Approved amount ₹{request.ApprovedAmount:N0} is outside product bounds.");
                }

                application.Approve(
                    adminId,
                    request.Notes,
                    request.ApprovalConditions,
                    request.ApprovedAmount,
                    request.ApprovedTenureMonths);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(request.RejectionReason))
                    return Result<LoanApplicationDetailDto>.Failure("Rejection reason is required.");

                application.Reject(adminId, request.RejectionReason!, request.Notes);
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, application.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Application {AppNumber} {Decision} by Admin {AdminId}",
            application.ApplicationNumber,
            request.Approve ? "approved" : "rejected",
            adminId);

        return Result<LoanApplicationDetailDto>.Success(application.ToDetailDto());
    }
}
