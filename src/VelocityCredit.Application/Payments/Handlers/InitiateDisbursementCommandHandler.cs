using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Abstractions.Models;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Admin-invoked handler that submits a Razorpay Routes transfer for the
/// sanctioned loan amount, persists the <see cref="DisbursementTransfer"/>,
/// and marks it as <c>Processing</c>. The background
/// <c>DisbursementPollingJob</c> monitors the transfer for UTR completion.
/// </summary>
public class InitiateDisbursementCommandHandler
    : BaseCommandHandler, IRequestHandler<InitiateDisbursementCommand, Result<DisbursementTransferDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public InitiateDisbursementCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<InitiateDisbursementCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<DisbursementTransferDto>> Handle(
        InitiateDisbursementCommand request,
        CancellationToken cancellationToken)
    {
        var adminUserId = GetCurrentUserId("initiate disbursement");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<DisbursementTransferDto>.Failure("Loan not found");

        if (loan.Status != LoanStatus.PendingDisbursement)
            return Result<DisbursementTransferDto>.Failure(
                $"Only loans in PendingDisbursement can be disbursed (current status: {loan.Status}).");

        var existing = await _unitOfWork.DisbursementTransfers.GetByLoanIdAsync(
            loan.Id, cancellationToken);
        if (existing is not null
            && existing.Status is DisbursementStatus.Processing or DisbursementStatus.Completed)
        {
            return Result<DisbursementTransferDto>.Success(existing.ToDto());
        }

        var transfer = existing ?? new DisbursementTransfer
        {
            LoanId = loan.Id,
            BorrowerId = loan.BorrowerId,
            Amount = loan.DisbursedAmount,
            Status = DisbursementStatus.Initiated,
            BeneficiaryName = request.BeneficiaryName,
            BeneficiaryAccountNumber = request.BeneficiaryAccountNumber,
            BeneficiaryIfsc = request.BeneficiaryIfsc,
            InitiatedAt = DateTime.UtcNow,
            InitiatedBy = adminUserId.ToString(),
        };

        if (existing is null)
            await _unitOfWork.DisbursementTransfers.AddAsync(transfer, cancellationToken);

        RazorpayTransferResult result;
        try
        {
            result = await _razorpay.CreateTransferAsync(
                request.BeneficiaryAccountNumber,
                request.BeneficiaryIfsc,
                request.BeneficiaryName,
                loan.DisbursedAmount,
                referenceId: $"VCD-{loan.Id}",
                cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay transfer creation failed for loan {LoanId}", loan.Id);
            transfer.MarkAsFailed(ex.Message);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<DisbursementTransferDto>.Failure(
                $"Razorpay transfer failed: {ex.Message}");
        }

        transfer.MarkAsProcessing(result.TransferId);

        // Transition the loan to Active now that the gateway has accepted the transfer;
        // the polling job later records UTR + completion timestamps.
        loan.MarkDisbursed(result.TransferId, DateTime.UtcNow);
        await _unitOfWork.Loans.UpdateAsync(loan, loan.RowVersion, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Initiated disbursement {TransferId} for loan {LoanId} (amount {Amount:0.00})",
            result.TransferId, loan.Id, loan.DisbursedAmount);

        return Result<DisbursementTransferDto>.Success(transfer.ToDto());
    }
}
