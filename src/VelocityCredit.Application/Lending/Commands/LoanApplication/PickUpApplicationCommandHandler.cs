using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Handles admin picking up an application for review. Uses RowVersion to prevent double-pickup.</summary>
public class PickUpApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<PickUpApplicationCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public PickUpApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<PickUpApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        PickUpApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("pick up application").ToString();

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<LoanApplicationDetailDto>.Failure("Application not found.");

        try
        {
            application.PickUpForReview(adminId);
        }
        catch (InvalidOperationException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, application.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Application {AppNumber} picked up for review by Admin {AdminId}",
            application.ApplicationNumber, adminId);

        return Result<LoanApplicationDetailDto>.Success(application.ToDetailDto());
    }
}
