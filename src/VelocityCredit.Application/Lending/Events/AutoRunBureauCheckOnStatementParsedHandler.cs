using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Events;
using VelocityCredit.Application.Lending.Commands.Borrower;

namespace VelocityCredit.Application.Lending.Events;

/// <summary>
/// Subscribes to <see cref="TransactionLogParsedEvent"/> and — if the
/// feature flag allows — dispatches <see cref="RunBureauCheckCommand"/>
/// at the tail of the bank-statement upload flow so the borrower sees
/// their bureau score on the same page as their generated financial
/// statement.
/// </summary>
/// <remarks>
/// <para>
/// This handler is deliberately decoupled from the parsing pipeline: the
/// upload is already persisted by the time we run. Any failure here is
/// logged and swallowed so it cannot roll back the user's upload.
/// </para>
/// <para>
/// Triggering is guarded by three conditions:
/// <list type="bullet">
///   <item>Feature flag <see cref="FeatureFlagKey"/> is enabled (default ON; hosts can disable via configuration until a real provider is wired).</item>
///   <item>The parsed log is linked to a borrower.</item>
///   <item>The borrower has a PAN and no valid cached score (checked here and also by <c>RunBureauCheckCommandHandler</c>).</item>
/// </list>
/// </para>
/// </remarks>
public sealed class AutoRunBureauCheckOnStatementParsedHandler
    : INotificationHandler<TransactionLogParsedEvent>
{
    /// <summary>Feature-flag name consulted via <see cref="IFeatureFlags"/>.</summary>
    public const string FeatureFlagKey = "AutoBureauCheckOnStatement";

    private readonly IMediator _mediator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFeatureFlags _featureFlags;
    private readonly ILogger<AutoRunBureauCheckOnStatementParsedHandler> _logger;

    public AutoRunBureauCheckOnStatementParsedHandler(
        IMediator mediator,
        IUnitOfWork unitOfWork,
        IFeatureFlags featureFlags,
        ILogger<AutoRunBureauCheckOnStatementParsedHandler> logger)
    {
        _mediator = mediator;
        _unitOfWork = unitOfWork;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    public async Task Handle(TransactionLogParsedEvent notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (notification.BorrowerId is null)
        {
            _logger.LogDebug(
                "Auto bureau check skipped for TransactionLog {TransactionLogId}: no borrower linked.",
                notification.TransactionLogId);
            return;
        }

        if (!_featureFlags.IsEnabled(FeatureFlagKey, defaultValue: true))
        {
            _logger.LogDebug(
                "Auto bureau check skipped for Borrower {BorrowerId}: feature flag disabled.",
                notification.BorrowerId);
            return;
        }

        Domain.Entities.Lending.Borrower? borrower;
        try
        {
            borrower = await _unitOfWork.Borrowers.GetByIdAsync(
                notification.BorrowerId.Value, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Auto bureau check: failed to load Borrower {BorrowerId}; skipping (best-effort).",
                notification.BorrowerId);
            return;
        }

        if (borrower is null)
        {
            _logger.LogDebug(
                "Auto bureau check skipped: Borrower {BorrowerId} not found.", notification.BorrowerId);
            return;
        }

        if (string.IsNullOrWhiteSpace(borrower.PanNumber))
        {
            _logger.LogDebug(
                "Auto bureau check skipped for Borrower {BorrowerId}: no PAN on profile.", borrower.Id);
            return;
        }

        if (borrower.HasValidBureauScore())
        {
            _logger.LogDebug(
                "Auto bureau check skipped for Borrower {BorrowerId}: existing score still valid until {ExpiresAt:u}.",
                borrower.Id, borrower.CibilScoreExpiresAtUtc);
            return;
        }

        try
        {
            var result = await _mediator.Send(
                new RunBureauCheckCommand(
                    BorrowerId: borrower.Id,
                    Force: false,
                    AllowAnyBorrower: true),
                cancellationToken);

            if (!result.IsSuccess)
            {
                _logger.LogInformation(
                    "Auto bureau check did not populate a score for Borrower {BorrowerId}: {Error}",
                    borrower.Id, result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Auto bureau check failed for Borrower {BorrowerId}; upload is unaffected.",
                borrower.Id);
        }
    }
}
