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
/// Creates a Razorpay customer (if the borrower does not already have one),
/// opens a Razorpay Subscription against the configured default plan, and
/// persists an <see cref="AutoDebitMandate"/> row in <c>Created</c> state.
/// The returned <c>short_url</c> is surfaced to the UI to complete the
/// e-mandate authorisation.
/// </summary>
public class SetupAutoDebitCommandHandler
    : BaseCommandHandler, IRequestHandler<SetupAutoDebitCommand, Result<AutoDebitSetupDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public SetupAutoDebitCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<SetupAutoDebitCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<AutoDebitSetupDto>> Handle(
        SetupAutoDebitCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("setup auto-debit");

        var planId = _razorpay.DefaultSubscriptionPlanId;
        if (string.IsNullOrWhiteSpace(planId))
            return Result<AutoDebitSetupDto>.Failure(
                "Razorpay subscription plan is not configured (Razorpay:DefaultSubscriptionPlanId).");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<AutoDebitSetupDto>.Failure("Loan not found");

        // Ownership: only the borrower on the loan can set up auto-debit for it.
        var borrowerForOwnership = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrowerForOwnership is null || loan.BorrowerId != borrowerForOwnership.Id)
            return Result<AutoDebitSetupDto>.Failure("Loan not found");

        if (loan.Status != LoanStatus.Active)
            return Result<AutoDebitSetupDto>.Failure(
                $"Auto-debit can only be set up for Active loans (current status: {loan.Status}).");

        // Detect any in-flight mandate (Created/Authenticated/Active), not just Active,
        // so a retry on the setup endpoint doesn't spawn a duplicate Razorpay subscription.
        var existing = await _unitOfWork.AutoDebitMandates.GetLatestByLoanIdAsync(
            loan.Id, cancellationToken);
        if (existing is not null
            && existing.Status is MandateStatus.Active
                or MandateStatus.Authenticated
                or MandateStatus.Created)
        {
            // Active mandate — no further action needed.
            if (existing.Status == MandateStatus.Active)
            {
                return Result<AutoDebitSetupDto>.Success(new AutoDebitSetupDto
                {
                    SubscriptionId = existing.RazorpaySubscriptionId ?? string.Empty,
                    AuthorizationUrl = string.Empty,
                });
            }

            // In-flight mandate (Created/Authenticated) — don't create a duplicate
            // subscription. The borrower must either complete the original e-mandate
            // flow or cancel it first.
            return Result<AutoDebitSetupDto>.Failure(
                $"Auto-debit setup is already in progress for this loan (status: {existing.Status}). "
                + "Complete the existing e-mandate authorisation or cancel the mandate before retrying.");
        }

        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(loan.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<AutoDebitSetupDto>.Failure("Borrower not found for this loan");

        string customerId;
        try
        {
            customerId = await _razorpay.CreateCustomerAsync(
                $"{borrower.FirstName} {borrower.LastName}".Trim(),
                borrower.Email,
                borrower.PhoneNumber,
                cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay customer creation failed for borrower {BorrowerId}", borrower.Id);
            return Result<AutoDebitSetupDto>.Failure(
                $"Failed to create Razorpay customer: {ex.Message}");
        }

        RazorpaySubscriptionResult subscription;
        try
        {
            // Remaining unpaid EMIs — the subscription runs for that many billing cycles.
            int remainingCycles = Math.Max(1, loan.TenureMonths - loan.PaidEmiCount);
            subscription = await _razorpay.CreateSubscriptionAsync(
                planId, customerId, remainingCycles, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Razorpay subscription creation failed for loan {LoanId}", loan.Id);
            return Result<AutoDebitSetupDto>.Failure(
                $"Failed to create Razorpay subscription: {ex.Message}");
        }

        var mandate = new AutoDebitMandate
        {
            LoanId = loan.Id,
            BorrowerId = loan.BorrowerId,
            Status = MandateStatus.Created,
            RazorpaySubscriptionId = subscription.SubscriptionId,
            RazorpayCustomerId = subscription.CustomerId,
            // Leave headroom on top of EMI for late fees, per the domain comment.
            MaxAmount = loan.EmiAmount * 1.5m,
            Frequency = "monthly",
        };

        await _unitOfWork.AutoDebitMandates.AddAsync(mandate, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Created auto-debit mandate {MandateId} (Razorpay sub {SubscriptionId}) for loan {LoanId}",
            mandate.Id, subscription.SubscriptionId, loan.Id);

        return Result<AutoDebitSetupDto>.Success(new AutoDebitSetupDto
        {
            SubscriptionId = subscription.SubscriptionId,
            AuthorizationUrl = subscription.ShortUrl ?? string.Empty,
        });
    }
}
