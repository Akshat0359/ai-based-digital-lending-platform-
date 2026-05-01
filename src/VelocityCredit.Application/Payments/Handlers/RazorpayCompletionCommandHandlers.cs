using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Common;
using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Phase 03 §22.2 (B2) — re-fetches the Razorpay hosted authorisation URL
/// for an in-flight auto-debit mandate so the borrower can resume an
/// abandoned setup. Critically, this handler MUST NOT create a new Razorpay
/// subscription: that would orphan the existing one and double-bill the
/// borrower if both were eventually authorised.
/// </summary>
public class ResumeAutoDebitSetupCommandHandler
    : BaseCommandHandler, IRequestHandler<ResumeAutoDebitSetupCommand, Result<AutoDebitSetupDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public ResumeAutoDebitSetupCommandHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<ResumeAutoDebitSetupCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<AutoDebitSetupDto>> Handle(
        ResumeAutoDebitSetupCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("resume auto-debit setup");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<AutoDebitSetupDto>.Failure("Loan not found");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || loan.BorrowerId != borrower.Id)
            return Result<AutoDebitSetupDto>.Failure("Loan not found");

        var mandate = await _unitOfWork.AutoDebitMandates.GetLatestByLoanIdAsync(
            loan.Id, cancellationToken);
        if (mandate is null)
            return Result<AutoDebitSetupDto>.Failure("No auto-debit setup is in progress for this loan.");

        // Resume only makes sense for not-yet-active mandates. For Active we
        // return the current subscription id (and an empty URL) — the UI then
        // surfaces the "already active" state. For Cancelled/Expired/Paused
        // the borrower must use the dedicated setup or resume endpoints.
        if (mandate.Status == MandateStatus.Active)
        {
            return Result<AutoDebitSetupDto>.Success(new AutoDebitSetupDto
            {
                SubscriptionId = mandate.RazorpaySubscriptionId ?? string.Empty,
                AuthorizationUrl = string.Empty,
            });
        }

        if (mandate.Status is not (MandateStatus.Created or MandateStatus.Authenticated))
        {
            return Result<AutoDebitSetupDto>.Failure(
                $"Cannot resume setup from mandate status '{mandate.Status}'. " +
                "Only Created or Authenticated mandates can be resumed.");
        }

        if (string.IsNullOrEmpty(mandate.RazorpaySubscriptionId))
            return Result<AutoDebitSetupDto>.Failure(
                "Mandate has no Razorpay subscription id; cannot resume setup.");

        Abstractions.Models.RazorpaySubscriptionResult subscription;
        try
        {
            subscription = await _razorpay.GetSubscriptionAsync(
                mandate.RazorpaySubscriptionId, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex,
                "Razorpay subscription fetch failed for {SubscriptionId}",
                mandate.RazorpaySubscriptionId);
            // Don't leak the upstream exception message — it can include
            // request ids, internal endpoints, or vendor-specific failure
            // text that's neither stable nor user-safe.
            return Result<AutoDebitSetupDto>.Failure(
                "We couldn't reach the payment gateway to resume mandate setup. " +
                "Please try again in a moment.");
        }

        return Result<AutoDebitSetupDto>.Success(new AutoDebitSetupDto
        {
            SubscriptionId = subscription.SubscriptionId,
            AuthorizationUrl = subscription.ShortUrl ?? string.Empty,
        });
    }
}

/// <summary>
/// Phase 03 §20.2 (A13) — admin-driven manual top-up entry on the merchant
/// funding ledger. Idempotent on (Source, ReferenceId) when ReferenceId is
/// supplied so duplicate submissions don't double-credit the runway projection.
/// </summary>
public class RecordFundingTopUpCommandHandler
    : BaseCommandHandler, IRequestHandler<RecordFundingTopUpCommand, Result<FundingLedgerEntryDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public RecordFundingTopUpCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RecordFundingTopUpCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<FundingLedgerEntryDto>> Handle(
        RecordFundingTopUpCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("record funding top-up");

        if (request.Amount <= 0)
            return Result<FundingLedgerEntryDto>.Failure("Top-up amount must be greater than 0.");

        if (string.IsNullOrWhiteSpace(request.Source))
            return Result<FundingLedgerEntryDto>.Failure("Source is required.");

        if (request.OccurredAt > DateTime.UtcNow.AddMinutes(5))
            return Result<FundingLedgerEntryDto>.Failure("Top-up cannot be back-dated to the future.");

        // Idempotency on (Source, ReferenceId) when both are populated — keeps
        // a re-submission of the same UTR from double-counting the inflow.
        if (!string.IsNullOrWhiteSpace(request.ReferenceId))
        {
            var existing = await _unitOfWork.MerchantFundingLedger.GetByReferenceAsync(
                request.Source, request.ReferenceId, cancellationToken);
            if (existing is not null)
            {
                Logger.LogInformation(
                    "Funding top-up {Source}/{Ref} already recorded; returning existing row {Id}.",
                    request.Source, request.ReferenceId, existing.Id);
                return Result<FundingLedgerEntryDto>.Success(existing.ToDto());
            }
        }

        MerchantFundingLedger row;
        try
        {
            row = MerchantFundingLedger.RecordTopUp(
                request.OccurredAt,
                request.Amount,
                request.Source,
                request.ReferenceId,
                balanceAfter: null,
                request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result<FundingLedgerEntryDto>.Failure(ex.Message);
        }

        await _unitOfWork.MerchantFundingLedger.AddAsync(row, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Recorded manual funding top-up {Id} for {Amount} {Currency} (source={Source}, ref={Ref}).",
            row.Id, row.Amount, row.Currency, row.Source, row.ReferenceId ?? "—");

        return Result<FundingLedgerEntryDto>.Success(row.ToDto());
    }
}

/// <summary>
/// Phase 03 §23.5 — KPI strip + projected runway. The handler queries
/// Razorpay for the latest balance (when available) and aggregates the
/// last-30-days inflows/outflows from the ledger.
/// </summary>
public class GetFundingBalanceQueryHandler
    : BaseCommandHandler, IRequestHandler<GetFundingBalanceQuery, Result<FundingBalanceSnapshotDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRazorpayService _razorpay;

    public GetFundingBalanceQueryHandler(
        IUnitOfWork unitOfWork,
        IRazorpayService razorpay,
        ICurrentUser currentUser,
        ILogger<GetFundingBalanceQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _razorpay = razorpay;
    }

    public async Task<Result<FundingBalanceSnapshotDto>> Handle(
        GetFundingBalanceQuery request,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var thirtyDaysAgo = now.AddDays(-30);
        var sevenDaysAgo = now.AddDays(-7);

        decimal currentBalance;
        try
        {
            var snap = await _razorpay.GetMerchantBalanceAsync(cancellationToken);
            currentBalance = snap.BalanceInRupees;
        }
        catch (Exception ex)
        {
            // Razorpay unreachable — fall back to the most-recent ledger
            // BalanceAfter snapshot. Returning zero is misleading, hence the
            // ledger fallback rather than failure.
            Logger.LogWarning(ex,
                "Razorpay balance fetch failed; falling back to ledger snapshot.");
            var snap = await _unitOfWork.MerchantFundingLedger.GetLatestBalanceAsync(cancellationToken);
            currentBalance = snap ?? 0m;
        }

        var disbursed30 = await _unitOfWork.MerchantFundingLedger.SumAmountAsync(
            FundingDirection.Disbursement, thirtyDaysAgo, now, cancellationToken);
        var topUp30 = await _unitOfWork.MerchantFundingLedger.SumAmountAsync(
            FundingDirection.TopUp, thirtyDaysAgo, now, cancellationToken);
        var disbursed7 = await _unitOfWork.MerchantFundingLedger.SumAmountAsync(
            FundingDirection.Disbursement, sevenDaysAgo, now, cancellationToken);

        var avgDailyDisbursement = disbursed7 / 7m;
        int? runway = null;
        if (avgDailyDisbursement > 0m)
        {
            // Floor — we report the worst-case day count, not optimistic.
            var days = currentBalance / avgDailyDisbursement;
            runway = days < 0 ? 0 : (int)Math.Floor(days);
        }

        return Result<FundingBalanceSnapshotDto>.Success(new FundingBalanceSnapshotDto
        {
            CurrentBalance = currentBalance,
            Disbursed30Days = disbursed30,
            ToppedUp30Days = topUp30,
            SevenDayAverageDisbursement = MoneyConstants.Round(avgDailyDisbursement),
            ProjectedRunwayDays = runway,
            SnapshotAt = now,
        });
    }
}

/// <summary>
/// Phase 03 §23.6 — read-only diagnostics view of the running Razorpay options.
/// Sensitive values (<c>KeySecret</c>, raw <c>WebhookSecret</c>, full <c>KeyId</c>)
/// are NEVER surfaced; only a masked id and a short HMAC fingerprint of the
/// webhook secret leave the host. Reads <see cref="IRazorpayOptionsView"/>,
/// the Application-layer projection of <c>IOptionsMonitor&lt;RazorpayOptions&gt;</c>
/// owned by Infrastructure.
/// </summary>
public class GetRazorpaySettingsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetRazorpaySettingsQuery, Result<RazorpaySettingsDto>>
{
    private readonly IRazorpayService _razorpay;
    private readonly IRazorpayOptionsView _optionsView;

    public GetRazorpaySettingsQueryHandler(
        IRazorpayService razorpay,
        IRazorpayOptionsView optionsView,
        ICurrentUser currentUser,
        ILogger<GetRazorpaySettingsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _razorpay = razorpay;
        _optionsView = optionsView;
    }

    public Task<Result<RazorpaySettingsDto>> Handle(
        GetRazorpaySettingsQuery request,
        CancellationToken cancellationToken)
    {
        var keyId = _razorpay.KeyId ?? string.Empty;
        var keyIdMasked = MaskKeyId(keyId);

        var snapshot = _optionsView.Snapshot;

        var fingerprint = ComputeFingerprint(snapshot.WebhookSecret);

        var dto = new RazorpaySettingsDto
        {
            Mode = _razorpay.Mode,
            KeyIdMasked = keyIdMasked,
            WebhookSecretFingerprint = fingerprint,
            DisbursementPollingFallback = snapshot.EnableDisbursementPollingFallback,
            AutoFetchSettlements = snapshot.AutoFetchSettlements,
            WebhookIpAllowListCount = snapshot.WebhookIpAllowListCount,
            BaseUrl = snapshot.BaseUrl,
            DefaultSubscriptionPlanIdConfigured =
                !string.IsNullOrWhiteSpace(_razorpay.DefaultSubscriptionPlanId),
            DisbursementSafetyBufferRupees = snapshot.DisbursementSafetyBufferRupees,
        };

        return Task.FromResult(Result<RazorpaySettingsDto>.Success(dto));
    }

    private static string MaskKeyId(string keyId)
    {
        if (string.IsNullOrEmpty(keyId)) return string.Empty;
        if (keyId.Length <= 4) return new string('*', keyId.Length);

        // rzp_test_abcdef1234 -> rzp_test_********1234
        var prefixEnd = keyId.LastIndexOf('_');
        if (prefixEnd > 0 && prefixEnd < keyId.Length - 1)
        {
            var head = keyId[..(prefixEnd + 1)];
            var tail = keyId[^4..];
            var masked = new string('*', Math.Max(4, keyId.Length - head.Length - 4));
            return $"{head}{masked}{tail}";
        }

        return string.Concat(new string('*', keyId.Length - 4), keyId.AsSpan(keyId.Length - 4));
    }

    private static string ComputeFingerprint(string? webhookSecret)
    {
        if (string.IsNullOrWhiteSpace(webhookSecret))
            return "unconfigured";

        // SHA-256 hash, first 8 hex chars — enough to verify the secret matches
        // the one in another environment without exposing it.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(webhookSecret));
        var sb = new StringBuilder(16);
        for (var i = 0; i < 4; i++)
            sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

/// <summary>Phase 03 §20.2 (A16) — canonical reconciliation lane catalogue.</summary>
public class ListReconciliationLanesQueryHandler
    : BaseCommandHandler, IRequestHandler<ListReconciliationLanesQuery, Result<IReadOnlyList<ReconciliationLaneDto>>>
{
    public ListReconciliationLanesQueryHandler(
        ICurrentUser currentUser,
        ILogger<ListReconciliationLanesQueryHandler> logger)
        : base(currentUser, logger)
    {
    }

    public Task<Result<IReadOnlyList<ReconciliationLaneDto>>> Handle(
        ListReconciliationLanesQuery request,
        CancellationToken cancellationToken)
    {
        // Closed catalogue — the reconciliation pipeline has three lanes,
        // each surfaced separately on the admin Reconciliation screen.
        IReadOnlyList<ReconciliationLaneDto> lanes = new[]
        {
            new ReconciliationLaneDto
            {
                Code = "Payments",
                DisplayName = "Captured Payments",
                Description = "Compare Captured/Refunded DB payments against Razorpay settlements.",
            },
            new ReconciliationLaneDto
            {
                Code = "Disbursements",
                DisplayName = "Disbursement Transfers",
                Description = "Compare Disbursed/Failed transfers against Razorpay payouts.",
            },
            new ReconciliationLaneDto
            {
                Code = "Refunds",
                DisplayName = "Refunds",
                Description = "Compare Pending/Processed refunds against Razorpay refund records.",
            },
        };

        return Task.FromResult(Result<IReadOnlyList<ReconciliationLaneDto>>.Success(lanes));
    }
}
