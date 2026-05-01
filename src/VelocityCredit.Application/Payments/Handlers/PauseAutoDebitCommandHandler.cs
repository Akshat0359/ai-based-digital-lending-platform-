using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Borrower-initiated pause of an active auto-debit mandate. Calls
/// <see cref="IRazorpayService.PauseSubscriptionAsync"/> and applies the
/// optimistic local <see cref="MandateStatus.Paused"/> transition. The
/// subsequent <c>subscription.paused</c> webhook is short-circuited as
/// idempotent. Phase 02 §11.8.
/// </summary>
public class PauseAutoDebitCommandHandler
    : BaseCommandHandler, IRequestHandler<PauseAutoDebitCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public PauseAutoDebitCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<PauseAutoDebitCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result> Handle(
        PauseAutoDebitCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("pause auto-debit");

        var mandate = await _unitOfWork.AutoDebitMandates.GetByIdAsync(request.MandateId, cancellationToken);
        if (mandate is null)
            return Result.Failure("Auto-debit mandate not found");

        // Ownership: the borrower must own the mandate.
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || mandate.BorrowerId != borrower.Id)
            return Result.Failure("Auto-debit mandate not found");

        if (mandate.Status == MandateStatus.Paused)
            return Result.Success(); // already paused — idempotent

        if (mandate.Status != MandateStatus.Active)
            return Result.Failure(
                $"Cannot pause mandate from status '{mandate.Status}'. Only Active mandates can be paused.");

        if (string.IsNullOrEmpty(mandate.RazorpaySubscriptionId))
            return Result.Failure("Mandate has no Razorpay subscription to pause.");

        try
        {
            await _razorpay.PauseSubscriptionAsync(
                mandate.RazorpaySubscriptionId, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Razorpay subscription pause failed for {SubscriptionId}",
                mandate.RazorpaySubscriptionId);
            return Result.Failure($"Failed to pause Razorpay subscription: {ex.Message}");
        }

        var rowVersion = mandate.RowVersion;
        mandate.Pause();

        await _unitOfWork.AutoDebitMandates.UpdateAsync(mandate, rowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Paused auto-debit mandate {MandateId} (Razorpay sub {SubscriptionId}); reason={Reason}",
            mandate.Id, mandate.RazorpaySubscriptionId, request.Reason ?? "—");

        return Result.Success();
    }
}
