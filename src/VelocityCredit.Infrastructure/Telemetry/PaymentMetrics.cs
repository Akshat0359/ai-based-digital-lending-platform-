using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// OpenTelemetry metrics instrumentation for payment operations.
/// Tracks payment creation, capture, failure, refund, and webhook processing.
/// </summary>
public sealed class PaymentMetrics
{
    public const string MeterName = "VelocityCredit.Payments";

    private readonly Counter<long> _paymentsCreated;
    private readonly Counter<long> _paymentsCaptured;
    private readonly Counter<long> _paymentsFailed;
    private readonly Counter<long> _paymentsRefunded;
    private readonly Counter<long> _webhooksProcessed;
    private readonly Histogram<double> _webhookDurationMs;
    private readonly Counter<long> _disbursementsInitiated;
    private readonly Counter<long> _disbursementsCompleted;

    public PaymentMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _paymentsCreated = meter.CreateCounter<long>(
            "velocity.payments.created",
            description: "Total payments created");

        _paymentsCaptured = meter.CreateCounter<long>(
            "velocity.payments.captured",
            description: "Total payments successfully captured");

        _paymentsFailed = meter.CreateCounter<long>(
            "velocity.payments.failed",
            description: "Total payments failed");

        _paymentsRefunded = meter.CreateCounter<long>(
            "velocity.payments.refunded",
            description: "Total payments refunded");

        _webhooksProcessed = meter.CreateCounter<long>(
            "velocity.payments.webhook_processed",
            description: "Total webhooks processed");

        _webhookDurationMs = meter.CreateHistogram<double>(
            "velocity.payments.webhook_duration_ms",
            unit: "ms",
            description: "Webhook processing time in milliseconds");

        _disbursementsInitiated = meter.CreateCounter<long>(
            "velocity.disbursements.initiated",
            description: "Total disbursements initiated");

        _disbursementsCompleted = meter.CreateCounter<long>(
            "velocity.disbursements.completed",
            description: "Total disbursements completed");
    }

    public void RecordPaymentCreated(string paymentType = "emi")
        => _paymentsCreated.Add(1, new KeyValuePair<string, object?>("type", paymentType));

    public void RecordPaymentCaptured()
        => _paymentsCaptured.Add(1);

    public void RecordPaymentFailed(string? reason = null)
        => _paymentsFailed.Add(1, new KeyValuePair<string, object?>("reason", reason ?? "unknown"));

    public void RecordPaymentRefunded()
        => _paymentsRefunded.Add(1);

    public void RecordWebhookProcessed(string eventType)
        => _webhooksProcessed.Add(1, new KeyValuePair<string, object?>("event", eventType));

    public void RecordWebhookDuration(double durationMs)
        => _webhookDurationMs.Record(durationMs);

    public void RecordDisbursementInitiated()
        => _disbursementsInitiated.Add(1);

    public void RecordDisbursementCompleted()
        => _disbursementsCompleted.Add(1);
}
