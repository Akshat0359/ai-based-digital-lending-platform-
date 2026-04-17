using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.AI.Commands.DetectAnomalies;
using VelocityCredit.Application.AI.Queries.GetFinancialHealth;

namespace VelocityCredit.Application.Analytics.Events;

/// <summary>
/// Orchestration-layer subscriber for <see cref="TransactionLogParsedEvent"/>.
/// When a borrower-linked statement has just been produced by the upload
/// pipeline, the handler best-effort triggers the downstream AI modules:
/// <list type="number">
///   <item>Anomaly detection across the newly parsed transactions</item>
///   <item>Financial health classification for the borrower</item>
/// </list>
/// Failures in either downstream module are logged but do not propagate —
/// the upload itself has already been persisted and must not be rolled back
/// by an AI side-effect. See <c>docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md §3.2</c>.
/// </summary>
public sealed class RunAiAssessmentsOnParsedLogHandler
    : INotificationHandler<TransactionLogParsedEvent>
{
    private readonly IMediator _mediator;
    private readonly ILogger<RunAiAssessmentsOnParsedLogHandler> _logger;

    public RunAiAssessmentsOnParsedLogHandler(
        IMediator mediator,
        ILogger<RunAiAssessmentsOnParsedLogHandler> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    public async Task Handle(TransactionLogParsedEvent notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (notification.BorrowerId is null)
        {
            _logger.LogDebug(
                "Skipping AI orchestration for transaction log {TransactionLogId}: no borrower linked",
                notification.TransactionLogId);
            return;
        }

        if (notification.RecordCount <= 0)
        {
            _logger.LogDebug(
                "Skipping AI orchestration for transaction log {TransactionLogId}: no parsed records",
                notification.TransactionLogId);
            return;
        }

        await TryRunAnomalyDetectionAsync(notification, cancellationToken);
        await TryRunFinancialHealthAsync(notification, cancellationToken);
    }

    private async Task TryRunAnomalyDetectionAsync(
        TransactionLogParsedEvent notification,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _mediator.Send(
                new DetectAnomaliesCommand(
                    BorrowerId: notification.BorrowerId!.Value,
                    TransactionLogId: notification.TransactionLogId),
                cancellationToken);

            if (!result.IsSuccess)
            {
                _logger.LogInformation(
                    "Automatic anomaly detection did not run for log {TransactionLogId}: {Error}",
                    notification.TransactionLogId,
                    result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Automatic anomaly detection failed for log {TransactionLogId}; skipping (best-effort)",
                notification.TransactionLogId);
        }
    }

    private async Task TryRunFinancialHealthAsync(
        TransactionLogParsedEvent notification,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _mediator.Send(
                new GetFinancialHealthQuery(notification.BorrowerId!.Value),
                cancellationToken);

            if (!result.IsSuccess)
            {
                _logger.LogInformation(
                    "Automatic financial health assessment did not run for log {TransactionLogId}: {Error}",
                    notification.TransactionLogId,
                    result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Automatic financial health assessment failed for log {TransactionLogId}; skipping (best-effort)",
                notification.TransactionLogId);
        }
    }
}
