using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>
/// Marks a loan as disbursed and recalculates EMI due dates from the actual disbursement date.
/// Runs in a transaction to keep loan + EMI updates atomic.
/// </summary>
public class MarkLoanDisbursedCommandHandler
    : BaseCommandHandler, IRequestHandler<MarkLoanDisbursedCommand, Result<LoanDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public MarkLoanDisbursedCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<MarkLoanDisbursedCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanDetailDto>> Handle(
        MarkLoanDisbursedCommand request,
        CancellationToken cancellationToken)
    {
        var adminId = GetCurrentUserId("mark loan disbursed").ToString();

        return await _unitOfWork.ExecuteWithRetryAsync(async () =>
        {
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                var loan = await _unitOfWork.Loans
                    .GetByIdWithDetailsAsync(request.LoanId, cancellationToken);

                if (loan is null)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure("Loan not found.");
                }

                if (loan.Status != LoanStatus.PendingDisbursement)
                {
                    await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                    return Result<LoanDetailDto>.Failure(
                        $"Loan is not in PendingDisbursement status. Current: {loan.Status}.");
                }

                // Update EMI due dates from actual disbursement date
                var disbursementDate = DateOnly.FromDateTime(request.DisbursedAt);
                foreach (var emi in loan.Emis.OrderBy(e => e.InstallmentNumber))
                {
                    emi.DueDate = AdjustDueDate(disbursementDate, emi.InstallmentNumber);
                    await _unitOfWork.Emis.UpdateAsync(emi, emi.RowVersion, cancellationToken);
                }

                // Set NextEmiDueDate on loan
                var firstEmi = loan.Emis.MinBy(e => e.InstallmentNumber);
                if (firstEmi is not null)
                    loan.NextEmiDueDate = firstEmi.DueDate;

                // Domain state transition
                loan.MarkDisbursed(request.DisbursementTransactionId, request.DisbursedAt);

                // Record status history
                await _unitOfWork.LoanStatusHistory.AddAsync(new LoanStatusHistory
                {
                    LoanId = loan.Id,
                    FromStatus = LoanStatus.PendingDisbursement,
                    ToStatus = LoanStatus.Active,
                    ChangedBy = adminId,
                    ChangedAt = DateTime.UtcNow,
                    Notes = $"Loan disbursed. TxnId: {request.DisbursementTransactionId ?? "N/A"}"
                }, cancellationToken);

                await _unitOfWork.Loans.UpdateAsync(loan, loan.RowVersion, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                Logger.LogInformation(
                    "Loan {LoanNumber} marked as disbursed by Admin {AdminId}. TxnId: {TxnId}",
                    loan.LoanNumber, adminId, request.DisbursementTransactionId ?? "N/A");

                var updated = await _unitOfWork.Loans
                    .GetByIdWithDetailsAsync(loan.Id, cancellationToken);
                return Result<LoanDetailDto>.Success(updated!.ToDetailDto());
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                Logger.LogError(ex, "Failed to mark loan {LoanId} as disbursed", request.LoanId);
                throw;
            }
        }, cancellationToken);
    }

    /// <summary>
    /// Calculates the EMI due date as disbursementDate + installmentNumber months,
    /// clamped to the last day of the month.
    /// </summary>
    private static DateOnly AdjustDueDate(DateOnly disbursementDate, int installmentNumber)
    {
        var rawDate = disbursementDate.AddMonths(installmentNumber);
        int daysInMonth = DateTime.DaysInMonth(rawDate.Year, rawDate.Month);
        return rawDate.Day > daysInMonth
            ? new DateOnly(rawDate.Year, rawDate.Month, daysInMonth)
            : rawDate;
    }
}
