using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Payments;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Services;

/// <summary>
/// Default implementation of <see cref="IRecurringChargePaymentResolver"/>.
/// Phase 02 §11.2.
/// </summary>
public sealed class RecurringChargePaymentResolver : IRecurringChargePaymentResolver
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<RecurringChargePaymentResolver> _logger;

    public RecurringChargePaymentResolver(
        IUnitOfWork unitOfWork,
        ILogger<RecurringChargePaymentResolver> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<RecurringChargeResolution> ResolveAsync(
        string razorpaySubscriptionId,
        string razorpayPaymentId,
        long amountInPaise,
        DateTime chargedAt,
        string? paymentMethod,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpaySubscriptionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(razorpayPaymentId);
        if (amountInPaise <= 0)
            throw new ArgumentOutOfRangeException(nameof(amountInPaise),
                "Recurring-charge amount must be positive.");

        // 4. Idempotent replay: if the payment id has already been booked, return it.
        var existing = await _unitOfWork.Payments
            .GetByRazorpayPaymentIdAsync(razorpayPaymentId, ct);
        if (existing is not null)
        {
            _logger.LogInformation(
                "subscription.charged idempotent — payment {RazorpayPaymentId} already booked",
                razorpayPaymentId);
            return new RecurringChargeResolution(existing, AlreadyExisted: true);
        }

        // 2. Lookup mandate. Active is the only legitimate state.
        var mandate = await _unitOfWork.AutoDebitMandates
            .GetByRazorpaySubscriptionIdAsync(razorpaySubscriptionId, ct);
        if (mandate is null)
            throw new RecurringChargeForUnknownMandateException(
                $"No mandate found for Razorpay subscription '{razorpaySubscriptionId}'.");

        if (mandate.Status != MandateStatus.Active)
            throw new RecurringChargeForUnknownMandateException(
                $"Mandate {mandate.Id} for subscription '{razorpaySubscriptionId}' is in status '{mandate.Status}', not Active.");

        // 3. Find next due EMI for the loan.
        var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(mandate.LoanId, ct)
            ?? throw new RecurringChargeForUnknownMandateException(
                $"Loan {mandate.LoanId} not found for mandate {mandate.Id}.");

        var emi = loan.Emis
            .Where(e => e.Status is EmiStatus.Due or EmiStatus.Overdue or EmiStatus.Upcoming)
            .OrderBy(e => e.InstallmentNumber)
            .FirstOrDefault();

        if (emi is null)
            throw new RecurringChargeForUnknownMandateException(
                $"No outstanding EMI on loan {mandate.LoanId} for recurring charge {razorpayPaymentId}.");

        var amount = MoneyConstants.Round(amountInPaise / 100m);

        // 5. Create the payment row.
        var sequence = await _unitOfWork.Payments.GetNextPaymentNumberSequenceAsync(ct);
        var payment = new Payment
        {
            LoanId = loan.Id,
            EmiId = emi.Id,
            BorrowerId = mandate.BorrowerId,
            // Server-side namespacing keeps recurring-charge receipts disjoint
            // from one-time-payment receipts under the existing
            // IX_Payments_Receipt unique index.
            Receipt = $"AD:{mandate.Id}:{emi.InstallmentNumber}",
            PaymentNumber = $"VCP-{chargedAt:yyyyMMdd}-{sequence:D5}",
            Amount = amount,
            Currency = MoneyConstants.DefaultCurrency,
            PaymentType = PaymentType.AutoDebit,
            Status = PaymentStatus.Captured,
            RazorpayPaymentId = razorpayPaymentId,
            RazorpaySignature = "Razorpay-Webhook",
            PaymentMethod = paymentMethod,
            InitiatedAt = chargedAt,
            CapturedAt = chargedAt,
        };
        await _unitOfWork.Payments.AddAsync(payment, ct);

        // 6. History row.
        await _unitOfWork.PaymentStatusHistory.AddAsync(
            PaymentStatusHistory.Create(
                payment.Id, PaymentStatus.Initiated, PaymentStatus.Captured,
                "Razorpay-Webhook", $"subscription.charged for mandate {mandate.Id}"),
            ct);

        // 7. Mark EMI paid + roll loan outstanding (and close loan if last EMI).
        if (emi.Status != EmiStatus.Paid)
        {
            emi.RecordPayment(amount, payment.PaymentNumber, chargedAt);
            if (emi.Status == EmiStatus.Paid)
                loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent);
        }

        // 8. Update mandate counters via the domain method (validates Active state and cap).
        mandate.RecordCharge(amount, chargedAt);

        return new RecurringChargeResolution(payment, AlreadyExisted: false);
    }
}
