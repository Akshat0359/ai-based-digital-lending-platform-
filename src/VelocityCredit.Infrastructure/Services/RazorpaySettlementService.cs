using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// Stub implementation of the Razorpay settlement service.
/// Returns empty results — actual implementation should call the Razorpay Settlements API.
/// <para>
/// <b>Production note:</b> This stub causes every reconciliation run to compare against zero
/// Razorpay records, producing misleading "clean" reports. Replace with a real
/// Razorpay API integration before enabling scheduled reconciliation in production.
/// </para>
/// </summary>
public class RazorpaySettlementService : IRazorpaySettlementService
{
    private readonly ILogger<RazorpaySettlementService> _logger;

    public RazorpaySettlementService(ILogger<RazorpaySettlementService> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<RazorpaySettlementEntry>> GetSettlementsAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        _logger.LogWarning(
            "RazorpaySettlementService.GetSettlementsAsync is a stub. " +
            "No settlements returned for period {From} to {To}. " +
            "Implement Razorpay Settlements API integration for production use.",
            from, to);

        return Task.FromResult<IReadOnlyList<RazorpaySettlementEntry>>(
            Array.Empty<RazorpaySettlementEntry>());
    }

    public Task<IReadOnlyList<RazorpaySettlementEntry>> ImportFromCsvAsync(
        Stream csvStream, CancellationToken ct = default)
    {
        _logger.LogWarning(
            "RazorpaySettlementService.ImportFromCsvAsync is a stub. " +
            "No settlements imported. Implement CSV parsing for production use.");

        return Task.FromResult<IReadOnlyList<RazorpaySettlementEntry>>(
            Array.Empty<RazorpaySettlementEntry>());
    }
}
