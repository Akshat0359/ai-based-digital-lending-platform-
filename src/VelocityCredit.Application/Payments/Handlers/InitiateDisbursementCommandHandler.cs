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
/// <remarks>
/// Retry semantics:
/// <list type="bullet">
///   <item>If a prior transfer is <c>Processing</c>/<c>Completed</c>, return it as-is.</item>
///   <item>If a prior transfer is <c>Failed</c>, reset it via <c>IncrementRetry()</c>
///   (Failed → Initiated) and attempt a fresh Razorpay transfer on the same row.</item>
///   <item>Otherwise insert a brand-new transfer row.</item>
/// </list>
/// All mutations use the tracked entity fetched via <c>GetByIdAsync</c> — the
/// initial <c>GetByLoanIdAsync</c> uses <c>AsNoTracking</c>, so we only use it
/// to discover existence + current status.
/// </remarks>
public class InitiateDisbursementCommandHandler
    : BaseCommandHandler, IRequestHandler<InitiateDisbursementCommand, Result<DisbursementTransferDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;
    private readonly IDisbursementBalanceGuard _balanceGuard;

    public InitiateDisbursementCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        IDisbursementBalanceGuard balanceGuard,
        ICurrentUser currentUser,
        ILogger<InitiateDisbursementCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
        _balanceGuard = balanceGuard;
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

        // Phase 02 §16.2 — pre-disbursement balance check (before any DB mutation
        // or Razorpay API call). Refuses up-front when the merchant balance is
        // below disbursedAmount + safetyBuffer, surfacing a clear admin-friendly
        // message so the operator can top up.
        var balance = await _balanceGuard.CheckAsync(loan.DisbursedAmount, cancellationToken);
        if (!balance.IsSufficient)
        {
            Logger.LogWarning(
                "Disbursement for loan {LoanId} blocked — insufficient Razorpay balance " +
                "({Balance:0.00} {Currency} < required {Required:0.00})",
                loan.Id, balance.CurrentBalance, balance.Currency, balance.RequiredBalance);
            return Result<DisbursementTransferDto>.Failure(
                $"Insufficient Razorpay balance — top-up required " +
                $"(balance ₹{balance.CurrentBalance:0.00}, required ₹{balance.RequiredBalance:0.00}).");
        }

        // Discover existing transfer (AsNoTracking) so we can decide new vs retry vs short-circuit.
        var snapshot = await _unitOfWork.DisbursementTransfers.GetByLoanIdAsync(
            loan.Id, cancellationToken);

        if (snapshot is not null
            && snapshot.Status is DisbursementStatus.Processing or DisbursementStatus.Completed)
        {
            return Result<DisbursementTransferDto>.Success(snapshot.ToDto());
        }

        // Resolve a tracked entity we can mutate + persist.
        DisbursementTransfer transfer;
        bool isNew;
        if (snapshot is null)
        {
            transfer = new DisbursementTransfer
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
            await _unitOfWork.DisbursementTransfers.AddAsync(transfer, cancellationToken);
            isNew = true;
        }
        else
        {
            // Re-fetch the tracked entity so domain mutations are persisted on save.
            var tracked = await _unitOfWork.DisbursementTransfers.GetByIdAsync(snapshot.Id, cancellationToken);
            if (tracked is null)
                return Result<DisbursementTransferDto>.Failure(
                    "Disbursement transfer row disappeared between lookup and retry.");

            if (tracked.Status == DisbursementStatus.Failed)
            {
                if (!tracked.CanRetry())
                    return Result<DisbursementTransferDto>.Failure(
                        $"Disbursement has exhausted retries ({tracked.RetryCount}/{tracked.MaxRetries}).");

                // Reset Failed → Initiated so MarkAsProcessing can transition from there.
                tracked.IncrementRetry(adminUserId, "Admin retry");
            }
            else if (tracked.Status != DisbursementStatus.Initiated)
            {
                return Result<DisbursementTransferDto>.Failure(
                    $"Disbursement transfer is in unexpected status '{tracked.Status}' for retry.");
            }

            // Refresh beneficiary details if the admin re-entered them.
            tracked.BeneficiaryName = request.BeneficiaryName;
            tracked.BeneficiaryAccountNumber = request.BeneficiaryAccountNumber;
            tracked.BeneficiaryIfsc = request.BeneficiaryIfsc;

            transfer = tracked;
            isNew = false;
        }

        RazorpayTransferResult result;
        try
        {
            result = await _razorpay.CreateTransferAsync(
                request.BeneficiaryAccountNumber,
                request.BeneficiaryIfsc,
                request.BeneficiaryName,
                loan.DisbursedAmount,
                referenceId: transfer.BuildReferenceId(),
                cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay transfer creation failed for loan {LoanId}", loan.Id);

            transfer.MarkAsFailed(ex.Message);
            if (!isNew)
                await _unitOfWork.DisbursementTransfers.UpdateAsync(
                    transfer, transfer.RowVersion, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<DisbursementTransferDto>.Failure(
                $"Razorpay transfer failed: {ex.Message}");
        }

        transfer.MarkAsProcessing(result.TransferId);
        if (!isNew)
            await _unitOfWork.DisbursementTransfers.UpdateAsync(
                transfer, transfer.RowVersion, cancellationToken);

        // Transition the loan to Active now that the gateway has accepted the transfer;
        // the polling job later records UTR + completion timestamps. A retry after the
        // loan was already marked Active is a no-op on the loan side.
        if (loan.Status == LoanStatus.PendingDisbursement)
        {
            loan.MarkDisbursed(result.TransferId, DateTime.UtcNow);
            await _unitOfWork.Loans.UpdateAsync(loan, loan.RowVersion, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Initiated disbursement {TransferId} for loan {LoanId} (amount {Amount:0.00})",
            result.TransferId, loan.Id, loan.DisbursedAmount);

        return Result<DisbursementTransferDto>.Success(transfer.ToDto());
    }
}
