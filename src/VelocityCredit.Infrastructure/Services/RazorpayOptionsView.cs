using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Adapts <see cref="IOptionsMonitor{TOptions}"/> of <see cref="RazorpayOptions"/>
/// to the layer-pure <see cref="IRazorpayOptionsView"/>. Keeps the Application
/// layer free of any Infrastructure type. Phase 03 §23.6.
/// </summary>
public sealed class RazorpayOptionsView : IRazorpayOptionsView
{
    private readonly IOptionsMonitor<RazorpayOptions> _monitor;

    public RazorpayOptionsView(IOptionsMonitor<RazorpayOptions> monitor)
    {
        _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
    }

    public RazorpayOptionsSnapshot Snapshot
    {
        get
        {
            var o = _monitor.CurrentValue;
            return new RazorpayOptionsSnapshot(
                BaseUrl: o.BaseUrl ?? string.Empty,
                WebhookSecret: o.WebhookSecret ?? string.Empty,
                EnableDisbursementPollingFallback: o.EnableDisbursementPollingFallback,
                AutoFetchSettlements: o.Reconciliation?.AutoFetchSettlements ?? false,
                WebhookIpAllowListCount: o.WebhookIpAllowList?.Length ?? 0,
                DisbursementSafetyBufferRupees: o.DisbursementSafetyBufferRupees,
                RefundDualApprovalThresholdRupees: o.RefundDualApprovalThresholdRupees);
        }
    }
}
