using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Infrastructure.Options;

namespace VelocityCredit.Infrastructure.Jobs;

public class DisbursementPollingJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DisbursementPollingJob> _logger;
    private readonly DisbursementPollingOptions _options;

    public DisbursementPollingJob(
        IServiceScopeFactory scopeFactory,
        ILogger<DisbursementPollingJob> logger,
        IOptions<BackgroundJobOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value.DisbursementPolling;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Disbursement polling job is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.IntervalMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Disbursement polling job failed");
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var razorpay = scope.ServiceProvider.GetRequiredService<IRazorpayService>();

        var pending = await unitOfWork.DisbursementTransfers.GetPendingTransfersAsync(ct);

        foreach (var transfer in pending)
        {
            try
            {
                if (string.IsNullOrEmpty(transfer.RazorpayTransferId)) continue;

                var detail = await razorpay.GetTransferDetailAsync(transfer.RazorpayTransferId, ct);

                if (detail.Status == "processed" && detail.UtrNumber is not null && detail.CompletedAt.HasValue)
                {
                    transfer.MarkAsCompleted(detail.UtrNumber, detail.CompletedAt.Value);
                    _logger.LogInformation("Disbursement {Id} completed with UTR {Utr}", transfer.Id, detail.UtrNumber);
                }
                else if (detail.FailureReason is not null)
                {
                    transfer.MarkAsFailed(detail.FailureReason);
                    _logger.LogWarning("Disbursement {Id} failed: {Reason}", transfer.Id, detail.FailureReason);
                }

                // Rate limit: small delay between Razorpay API calls
                await Task.Delay(500, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error polling disbursement {Id}", transfer.Id);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
