using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Services.Razorpay;

/// <summary>
/// Phase 02 §18.4 — OpenTelemetry meter exposing the Razorpay-specific signals.
/// Singleton: created once and shared across the dispatcher / handlers /
/// outbound API calls. The names follow the matrix in §18.4.
/// </summary>
public sealed class RazorpayMetrics
{
    public const string MeterName = "VelocityCredit.Razorpay";

    private readonly Meter _meter;

    public Counter<long> WebhookEventsReceived { get; }
    public Counter<long> WebhookEventsProcessed { get; }
    public Counter<long> WebhookEventsFailed { get; }
    public Histogram<double> WebhookDispatchDurationMs { get; }
    public Histogram<double> ApiCallDurationMs { get; }
    public Counter<long> ApiErrors { get; }

    public Counter<long> MandateChargeSuccess { get; }
    public Counter<long> MandateChargeFailure { get; }
    public Counter<long> RefundProcessed { get; }
    public Counter<long> DisputeOpened { get; }
    public Counter<long> DisbursementCompleted { get; }

    private double _merchantBalanceRupees;

    public RazorpayMetrics(IMeterFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _meter = factory.Create(MeterName);

        WebhookEventsReceived = _meter.CreateCounter<long>(
            "razorpay.webhook.events_received",
            unit: "{event}",
            description: "Webhook deliveries received from Razorpay (deduped at the dispatcher).");
        WebhookEventsProcessed = _meter.CreateCounter<long>(
            "razorpay.webhook.events_processed",
            unit: "{event}",
            description: "Webhook deliveries processed successfully by a handler.");
        WebhookEventsFailed = _meter.CreateCounter<long>(
            "razorpay.webhook.events_failed",
            unit: "{event}",
            description: "Webhook deliveries that raised an exception during dispatch.");
        WebhookDispatchDurationMs = _meter.CreateHistogram<double>(
            "razorpay.webhook.dispatch_duration_ms",
            unit: "ms",
            description: "Wall-clock time from envelope parse to handler return.");

        ApiCallDurationMs = _meter.CreateHistogram<double>(
            "razorpay.api.call_duration_ms",
            unit: "ms",
            description: "Latency of outbound calls to the Razorpay REST API.");
        ApiErrors = _meter.CreateCounter<long>(
            "razorpay.api.errors",
            unit: "{error}",
            description: "Outbound Razorpay API calls that returned a non-2xx status or threw.");

        MandateChargeSuccess = _meter.CreateCounter<long>(
            "mandate.charge.success",
            unit: "{charge}",
            description: "Auto-debit charges that resolved to PaymentStatus.Captured.");
        MandateChargeFailure = _meter.CreateCounter<long>(
            "mandate.charge.failure",
            unit: "{charge}",
            description: "Auto-debit charges that failed (insufficient funds, mandate paused, etc).");
        RefundProcessed = _meter.CreateCounter<long>(
            "refund.processed",
            unit: "{refund}",
            description: "Refunds that completed end-to-end (refund.processed webhook).");
        DisputeOpened = _meter.CreateCounter<long>(
            "dispute.opened",
            unit: "{dispute}",
            description: "Disputes opened (payment.dispute.created webhook).");
        DisbursementCompleted = _meter.CreateCounter<long>(
            "disbursement.completed",
            unit: "{transfer}",
            description: "Disbursement transfers that reached Completed (UTR confirmed).");

        _meter.CreateObservableGauge(
            "merchant.balance_rupees",
            () => _merchantBalanceRupees,
            unit: "INR",
            description: "Latest observed Razorpay merchant balance (rupees) — updated by BalanceSnapshotJob.");
    }

    /// <summary>Updates the gauge value reported by the next pull from the OpenTelemetry collector.</summary>
    public void SetMerchantBalance(decimal balanceInRupees) =>
        _merchantBalanceRupees = (double)balanceInRupees;
}
