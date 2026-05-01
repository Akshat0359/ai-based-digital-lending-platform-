using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Borrower-initiated resume of a paused auto-debit mandate. Calls
/// <see cref="IRazorpayService.ResumeSubscriptionAsync"/> and applies the
/// optimistic local <see cref="MandateStatus.Active"/> transition. Razorpay
/// schedules the next debit; the subsequent <c>subscription.resumed</c>
/// webhook is short-circuited as idempotent. Phase 02 §11.8.
/// </summary>
public class ResumeAutoDebitCommandHandler
    : BaseCommandHandler, IRequestHandler<ResumeAutoDebitCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public ResumeAutoDebitCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<ResumeAutoDebitCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result> Handle(
        ResumeAutoDebitCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("resume auto-debit");

        var mandate = await _unitOfWork.AutoDebitMandates.GetByIdAsync(request.MandateId, cancellationToken);
        if (mandate is null)
            return Result.Failure("Auto-debit mandate not found");

        // Ownership: the borrower must own the mandate.
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || mandate.BorrowerId != borrower.Id)
            return Result.Failure("Auto-debit mandate not found");

        if (mandate.Status == MandateStatus.Active)
            return Result.Success(); // already active — idempotent

        if (mandate.Status != MandateStatus.Paused)
            return Result.Failure(
                $"Cannot resume mandate from status '{mandate.Status}'. Only Paused mandates can be resumed.");

        if (string.IsNullOrEmpty(mandate.RazorpaySubscriptionId))
            return Result.Failure("Mandate has no Razorpay subscription to resume.");

        try
        {
            await _razorpay.ResumeSubscriptionAsync(
                mandate.RazorpaySubscriptionId, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Razorpay subscription resume failed for {SubscriptionId}",
                mandate.RazorpaySubscriptionId);
            return Result.Failure($"Failed to resume Razorpay subscription: {ex.Message}");
        }

        // Local optimistic transition: Razorpay's resume scheduling resolves
        // a fresh charge_at on its side; the subscription.resumed webhook
        // refreshes NextDebitDate when it arrives. Until then we project a
        // best-effort ~30-day-out next debit so the borrower screen renders.
        var nextDebitDate = mandate.NextDebitDate
            ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));

        var rowVersion = mandate.RowVersion;
        mandate.Resume(nextDebitDate);

        await _unitOfWork.AutoDebitMandates.UpdateAsync(mandate, rowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Resumed auto-debit mandate {MandateId} (Razorpay sub {SubscriptionId}); next debit ~ {NextDebit}",
            mandate.Id, mandate.RazorpaySubscriptionId, nextDebitDate);

        return Result.Success();
    }
}
