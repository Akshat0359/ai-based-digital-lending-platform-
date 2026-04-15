namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Retrieves Razorpay settlement data for reconciliation.
/// Supports both API-based retrieval and CSV import.
/// </summary>
public interface IRazorpaySettlementService
{
    /// <summary>
    /// Fetches settlement entries from Razorpay for the given date range.
    /// </summary>
    Task<IReadOnlyList<RazorpaySettlementEntry>> GetSettlementsAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>
    /// Imports settlement entries from a Razorpay CSV export stream.
    /// </summary>
    Task<IReadOnlyList<RazorpaySettlementEntry>> ImportFromCsvAsync(
        Stream csvStream, CancellationToken ct = default);
}

/// <summary>A single Razorpay settlement entry.</summary>
public sealed record RazorpaySettlementEntry(
    string PaymentId,
    string SettlementId,
    decimal Amount,
    decimal Fee,
    decimal Tax,
    DateTimeOffset CapturedAt,
    string? Method,
    string? OrderId);
