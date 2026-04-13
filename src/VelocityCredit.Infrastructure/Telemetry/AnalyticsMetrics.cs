using System.Diagnostics.Metrics;

namespace VelocityCredit.Infrastructure.Telemetry;

/// <summary>
/// OpenTelemetry metrics instrumentation for analytics operations.
/// Tracks bank statement uploads, parse duration, and transaction processing.
/// </summary>
public sealed class AnalyticsMetrics
{
    public const string MeterName = "VelocityCredit.Analytics";

    private readonly Counter<long> _uploads;
    private readonly Histogram<double> _parseDurationMs;
    private readonly Counter<long> _transactionsParsed;

    public AnalyticsMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _uploads = meter.CreateCounter<long>(
            "velocity.analytics.uploads",
            description: "Total bank statements uploaded");

        _parseDurationMs = meter.CreateHistogram<double>(
            "velocity.analytics.parse_duration_ms",
            unit: "ms",
            description: "Parse time by file type in milliseconds");

        _transactionsParsed = meter.CreateCounter<long>(
            "velocity.analytics.transactions_parsed",
            description: "Total transaction records parsed");
    }

    public void RecordUpload(string fileType)
        => _uploads.Add(1, new KeyValuePair<string, object?>("file_type", fileType));

    public void RecordParseDuration(double durationMs, string fileType)
        => _parseDurationMs.Record(durationMs,
            new KeyValuePair<string, object?>("file_type", fileType));

    public void RecordTransactionsParsed(long count)
        => _transactionsParsed.Add(count);
}
