using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Enums;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

/// <summary>
/// Phase 02 §13.3 — periodic safety net for refunds stuck in
/// <see cref="RefundStatus.Pending"/> longer than
/// <see cref="RefundReconcileOptions.PendingThresholdHours"/>. For each
/// candidate the job calls <see cref="IRazorpayService.GetRefundDetailAsync"/>
/// and applies the resolved Razorpay status — covering the gap when the
/// <c>refund.processed</c> / <c>refund.failed</c> webhook never arrives.
/// </summary>
public sealed class RefundReconcileJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RefundReconcileJob> _logger;
    private readonly RefundReconcileOptions _options;

    public RefundReconcileJob(
        IServiceScopeFactory scopeFactory,
        ILogger<RefundReconcileJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.RefundReconcile;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Refund reconcile job is disabled");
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
                _logger.LogError(ex, "Refund reconcile job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        var threshold = DateTime.UtcNow.AddHours(-Math.Max(1, _options.PendingThresholdHours));

        using var scope = _scopeFactory.CreateScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var razorpay = scope.ServiceProvider.GetRequiredService<IRazorpayService>();
        var finalizer = scope.ServiceProvider
            .GetRequiredService<global::VelocityCredit.Application.Payments.Services.IRefundFinalizer>();

        var candidates = await uow.Refunds.GetPendingOlderThanAsync(threshold, ct);
        if (candidates.Count == 0) return;

        _logger.LogInformation(
            "Refund reconcile job inspecting {Count} stale refunds (older than {Threshold:o})",
            candidates.Count, threshold);

        foreach (var refund in candidates)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(refund.RazorpayRefundId))
                continue;

            try
            {
                var detail = await razorpay.GetRefundDetailAsync(refund.RazorpayRefundId, ct);
                var rowVersion = refund.RowVersion;

                switch ((detail.Status ?? string.Empty).ToLowerInvariant())
                {
                    case "processed":
                        if (refund.Status != RefundStatus.Processed)
                        {
                            refund.MarkProcessed(
                                razorpayRefundId: refund.RazorpayRefundId!,
                                processedAt: detail.ProcessedAt ?? DateTime.UtcNow,
                                arnNumber: detail.Arn);
                            // Run the same payment-side reconciliation the
                            // refund.processed webhook would have run, so the
                            // parent Payment status, EMI, and Loan outstanding
                            // are kept consistent when the webhook is missed.
                            await finalizer.ApplyAsync(refund, ct);
                            await uow.Refunds.UpdateAsync(refund, rowVersion, ct);
                        }
                        break;
                    case "failed":
                        if (refund.Status != RefundStatus.Failed)
                        {
                            refund.MarkFailed(
                                detail.FailureReason ?? "Reconciled as failed by RefundReconcileJob");
                            await uow.Refunds.UpdateAsync(refund, rowVersion, ct);
                        }
                        break;
                    default:
                        // Still pending on Razorpay side — log and try again next pass.
                        _logger.LogDebug(
                            "Refund {RefundId} (Razorpay {RzpId}) still in status '{Status}'",
                            refund.Id, refund.RazorpayRefundId, detail.Status);
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Refund reconcile job failed for refund {RefundId} (Razorpay {RzpId})",
                    refund.Id, refund.RazorpayRefundId);
            }
        }

        await uow.SaveChangesAsync(ct);
    }
}
