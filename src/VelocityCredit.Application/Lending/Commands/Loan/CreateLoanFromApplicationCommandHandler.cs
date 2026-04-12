using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>
/// Creates a Loan entity from an Approved application, generates the EMI schedule,
/// and records the initial loan status history — all in a single transaction.
/// </summary>
public class CreateLoanFromApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<CreateLoanFromApplicationCommand, Result<LoanDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateLoanFromApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<CreateLoanFromApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanDetailDto>> Handle(
        CreateLoanFromApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("create loan from application").ToString();

        return await _unitOfWork.ExecuteWithRetryAsync(async () =>
        {
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var application = await _unitOfWork.LoanApplications
                    .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

                if (application is null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure("Application not found.");
                }

                if (application.GetEffectiveStatus() != ApplicationStatus.Approved)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure(
                        $"Loan can only be created from an Approved application. Current status: {application.GetEffectiveStatus()}.");
                }

                // Idempotency: prevent duplicate loans for the same application
                var existingLoan = await _unitOfWork.Loans
                    .GetByApplicationIdAsync(request.ApplicationId, cancellationToken);
                if (existingLoan is not null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure(
                        $"A loan already exists for this application: {existingLoan.LoanNumber}.");
                }

                var product = await _unitOfWork.LoanProducts
                    .GetByIdAsync(application.LoanProductId, cancellationToken);
                if (product is null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure("Loan product not found.");
                }

                // Generate LoanNumber: VCL-{YYYYMMDD}-{seq:D5}
                var seq = await _unitOfWork.Loans
                    .GetNextLoanNumberSequenceAsync(cancellationToken);
                var loanNumber = $"VCL-{DateTime.UtcNow:yyyyMMdd}-{seq:D5}";

                // Create loan via domain factory
                var loan = Domain.Entities.Lending.Loan.Create(application, product, loanNumber);

                // Generate EMI schedule
                var emis = loan.GenerateEmiSchedule();

                // Persist loan
                var createdLoan = await _unitOfWork.Loans.AddAsync(loan, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // Persist EMIs (now that loan has an Id)
                foreach (var emi in emis)
                    emi.LoanId = createdLoan.Id;
                await _unitOfWork.Emis.AddRangeAsync(emis, cancellationToken);

                // Record status history
                await _unitOfWork.LoanStatusHistory.AddAsync(new LoanStatusHistory
                {
                    LoanId = createdLoan.Id,
                    FromStatus = LoanStatus.PendingDisbursement,
                    ToStatus = LoanStatus.PendingDisbursement,
                    ChangedBy = adminId,
                    ChangedAt = DateTime.UtcNow,
                    Notes = "Loan created from approved application."
                }, cancellationToken);

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                // Reload with full details for the response
                var loanWithDetails = await _unitOfWork.Loans
                    .GetByIdWithDetailsAsync(createdLoan.Id, cancellationToken);

                Logger.LogInformation(
                    "Loan {LoanNumber} created for Application {AppNumber} by Admin {AdminId}",
                    loanNumber, application.ApplicationNumber, adminId);

                return Result<LoanDetailDto>.Success(loanWithDetails!.ToDetailDto());
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                Logger.LogError(ex, "Failed to create loan for Application {ApplicationId}", request.ApplicationId);
                throw;
            }
        }, cancellationToken);
    }
}
