using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Phase 02 §11.7 — periodic sweep that flags e-NACH mandates which have
/// remained in <c>Created</c> longer than
/// <see cref="MandateStuckOptions.StuckThresholdHours"/>. The job emits a
/// structured warning per stuck mandate so operations dashboards can alert
/// on prolonged authorisation hangs (typically caused by the borrower never
/// completing the bank's e-mandate consent flow).
/// </summary>
public sealed class MandateStuckJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MandateStuckJob> _logger;
    private readonly MandateStuckOptions _options;

    public MandateStuckJob(
        IServiceScopeFactory scopeFactory,
        ILogger<MandateStuckJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.MandateStuck;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Mandate stuck job is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes)));
        do
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Mandate stuck job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        var threshold = DateTime.UtcNow.AddHours(-Math.Max(1, _options.StuckThresholdHours));

        using var scope = _scopeFactory.CreateScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var stuck = await uow.AutoDebitMandates.GetStuckCreatedOlderThanAsync(threshold, ct);
        if (stuck.Count == 0) return;

        _logger.LogWarning(
            "Mandate stuck job found {Count} mandates stuck in Created beyond {Threshold:o}",
            stuck.Count, threshold);

        foreach (var mandate in stuck)
        {
            ct.ThrowIfCancellationRequested();
            _logger.LogWarning(
                "Stuck mandate {MandateId} for loan {LoanId}, borrower {BorrowerId}, " +
                "Razorpay sub {SubId}; created {CreatedAt:o}",
                mandate.Id, mandate.LoanId, mandate.BorrowerId,
                mandate.RazorpaySubscriptionId ?? "<none>",
                mandate.CreatedAtUtc);
        }
    }
}
