using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Handles borrower-initiated application cancellation.</summary>
public class CancelLoanApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<CancelLoanApplicationCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public CancelLoanApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<CancelLoanApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        CancelLoanApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("cancel loan application");

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<LoanApplicationDetailDto>.Failure("Application not found.");

        // Ownership check
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || application.BorrowerId != borrower.Id)
            return Result<LoanApplicationDetailDto>.Failure("Access denied.");

        try
        {
            application.Cancel(request.CancellationReason);
        }
        catch (InvalidOperationException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, application.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Application {AppNumber} cancelled by Borrower {BorrowerId}",
            application.ApplicationNumber, borrower.Id);

        return Result<LoanApplicationDetailDto>.Success(application.ToDetailDto());
    }
}
