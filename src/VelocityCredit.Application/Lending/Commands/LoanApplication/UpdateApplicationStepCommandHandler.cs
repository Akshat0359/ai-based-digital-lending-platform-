using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Handles wizard step auto-save. Minimal validation — full validation happens on Submit.</summary>
public class UpdateApplicationStepCommandHandler
    : BaseCommandHandler, IRequestHandler<UpdateApplicationStepCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateApplicationStepCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<UpdateApplicationStepCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        UpdateApplicationStepCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("update application step");

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<LoanApplicationDetailDto>.Failure("Application not found.");

        // Ownership check — borrower must own this application
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || application.BorrowerId != borrower.Id)
            return Result<LoanApplicationDetailDto>.Failure("Access denied.");

        try
        {
            application.UpdateStep(request.StepNumber, request.StepData);
        }
        catch (InvalidOperationException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, application.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<LoanApplicationDetailDto>.Success(application.ToDetailDto());
    }
}
