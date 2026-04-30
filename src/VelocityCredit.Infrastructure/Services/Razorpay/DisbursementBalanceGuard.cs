using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// Phase 02 §16.2 — default <see cref="IDisbursementBalanceGuard"/>. Reads the
/// safety-buffer threshold from <see cref="RazorpayOptions.DisbursementSafetyBufferRupees"/>
/// and the live balance via <see cref="IRazorpayService.GetMerchantBalanceAsync"/>.
/// </summary>
public sealed class DisbursementBalanceGuard : IDisbursementBalanceGuard
{
    private readonly IRazorpayService _razorpay;
    private readonly IOptionsMonitor<RazorpayOptions> _options;
    private readonly ILogger<DisbursementBalanceGuard> _logger;

    public DisbursementBalanceGuard(
        IRazorpayService razorpay,
        IOptionsMonitor<RazorpayOptions> options,
        ILogger<DisbursementBalanceGuard> logger)
    {
        _razorpay = razorpay;
        _options = options;
        _logger = logger;
    }

    public async Task<DisbursementBalanceCheckResult> CheckAsync(decimal amount, CancellationToken ct = default)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");

        var buffer = _options.CurrentValue.DisbursementSafetyBufferRupees;
        if (buffer < 0) buffer = 0m;
        var required = amount + buffer;

        var snapshot = await _razorpay.GetMerchantBalanceAsync(ct);

        if (snapshot.BalanceInRupees < required)
        {
            _logger.LogWarning(
                "Pre-disbursement balance check failed: balance={Balance:0.00} {Ccy} < required={Required:0.00} (amount={Amount:0.00} + buffer={Buffer:0.00})",
                snapshot.BalanceInRupees, snapshot.Currency, required, amount, buffer);
            return DisbursementBalanceCheckResult.NotSufficient(
                snapshot.BalanceInRupees, required, snapshot.Currency);
        }

        return DisbursementBalanceCheckResult.Sufficient(
            snapshot.BalanceInRupees, required, snapshot.Currency);
    }
}
