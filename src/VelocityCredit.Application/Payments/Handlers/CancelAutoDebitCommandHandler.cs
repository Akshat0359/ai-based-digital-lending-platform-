using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Cancels an active auto-debit mandate at Razorpay and records the
/// <c>Cancelled</c> transition locally.
/// </summary>
public class CancelAutoDebitCommandHandler
    : BaseCommandHandler, IRequestHandler<CancelAutoDebitCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public CancelAutoDebitCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<CancelAutoDebitCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result> Handle(
        CancelAutoDebitCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("cancel auto-debit");

        var mandate = await _unitOfWork.AutoDebitMandates.GetByIdAsync(request.MandateId, cancellationToken);
        if (mandate is null)
            return Result.Failure("Auto-debit mandate not found");

        // Ownership: the borrower must own the mandate before cancelling.
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || mandate.BorrowerId != borrower.Id)
            return Result.Failure("Auto-debit mandate not found");

        if (mandate.Status is MandateStatus.Cancelled or MandateStatus.Expired)
            return Result.Failure($"Mandate is already {mandate.Status}.");

        if (!string.IsNullOrEmpty(mandate.RazorpaySubscriptionId))
        {
            try
            {
                await _razorpay.CancelSubscriptionAsync(
                    mandate.RazorpaySubscriptionId, cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex,
                    "Razorpay subscription cancellation failed for {SubscriptionId}",
                    mandate.RazorpaySubscriptionId);
                return Result.Failure($"Failed to cancel Razorpay subscription: {ex.Message}");
            }
        }

        mandate.Cancel(
            reason: $"Cancelled by user {CurrentUser.UserId ?? "System"}",
            cancelledAt: DateTime.UtcNow);

        await _unitOfWork.AutoDebitMandates.UpdateAsync(mandate, mandate.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Cancelled auto-debit mandate {MandateId}", mandate.Id);
        return Result.Success();
    }
}
