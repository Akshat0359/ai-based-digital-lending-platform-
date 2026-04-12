using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Guarantor;

/// <summary>Handles borrower-initiated guarantor removal. Only allowed on Draft applications.</summary>
public class RemoveGuarantorCommandHandler
    : BaseCommandHandler, IRequestHandler<RemoveGuarantorCommand, Result<bool>>
{
    private readonly IUnitOfWork _unitOfWork;

    public RemoveGuarantorCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RemoveGuarantorCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        RemoveGuarantorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("remove guarantor");

        var guarantor = await _unitOfWork.Guarantors.GetByIdAsync(request.GuarantorId, cancellationToken);
        if (guarantor is null)
            return Result<bool>.Failure("Guarantor not found.");

        // Load the application for ownership + status check
        var application = await _unitOfWork.LoanApplications
            .GetByIdAsync(guarantor.LoanApplicationId, cancellationToken);
        if (application is null)
            return Result<bool>.Failure("Associated application not found.");

        // Ownership check
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || application.BorrowerId != borrower.Id)
            return Result<bool>.Failure("Access denied.");

        // Only Draft applications can have guarantors removed
        if (application.Status != ApplicationStatus.Draft)
            return Result<bool>.Failure(
                "Guarantors can only be removed from a Draft application.");

        await _unitOfWork.Guarantors.DeleteAsync(guarantor, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Guarantor {GuarantorId} removed from Application {AppId}",
            request.GuarantorId, guarantor.LoanApplicationId);

        return Result<bool>.Success(true);
    }
}
