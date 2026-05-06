using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Lending.Commands.Borrower;

namespace VelocityCredit.Application.Lending.Events;

/// <summary>
/// Subscribes to <see cref="BorrowerProfileCreatedEvent"/> and — if the
/// feature flag allows — dispatches <see cref="RunBureauCheckCommand"/>
/// immediately after a borrower submits their profile on
/// <c>/onboarding/kyc</c>, so the CIBIL score is already cached by the
/// time they reach the dashboard or proceed to upload a bank statement.
/// </summary>
/// <remarks>
/// <para>
/// This handler is deliberately decoupled from the command pipeline: the
/// borrower row is already persisted by the time we run. Any failure here is
/// logged and swallowed so it cannot affect the user-visible profile-creation
/// outcome. It complements <see cref="AutoRunBureauCheckOnStatementParsedHandler"/>,
/// which fires the same command at the tail of the bank-statement upload
/// flow as a safety net for borrowers whose cached score has expired.
/// </para>
/// <para>
/// Triggering is guarded by three conditions:
/// <list type="bullet">
///   <item>Feature flag <see cref="FeatureFlagKey"/> is enabled (default ON; hosts can disable via configuration until a real provider is wired).</item>
///   <item>The created borrower has a PAN number on file (signalled via <see cref="BorrowerProfileCreatedEvent.HasPanNumber"/>).</item>
///   <item>The borrower exists and has no still-valid cached score (also re-checked by <c>RunBureauCheckCommandHandler</c>).</item>
/// </list>
/// </para>
/// </remarks>
public sealed class AutoRunBureauCheckOnProfileCreatedHandler
    : INotificationHandler<BorrowerProfileCreatedEvent>
{
    /// <summary>Feature-flag name consulted via <see cref="IFeatureFlags"/>.</summary>
    public const string FeatureFlagKey = "AutoBureauCheckOnProfileCreated";

    private readonly IMediator _mediator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFeatureFlags _featureFlags;
    private readonly ILogger<AutoRunBureauCheckOnProfileCreatedHandler> _logger;

    public AutoRunBureauCheckOnProfileCreatedHandler(
        IMediator mediator,
        IUnitOfWork unitOfWork,
        IFeatureFlags featureFlags,
        ILogger<AutoRunBureauCheckOnProfileCreatedHandler> logger)
    {
        _mediator = mediator;
        _unitOfWork = unitOfWork;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    public async Task Handle(BorrowerProfileCreatedEvent notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        if (!notification.HasPanNumber)
        {
            _logger.LogDebug(
                "Auto bureau check skipped for Borrower {BorrowerId}: no PAN on profile.",
                notification.BorrowerId);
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
                notification.BorrowerId, cancellationToken);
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
                "Auto bureau check failed for Borrower {BorrowerId}; profile creation is unaffected.",
                borrower.Id);
        }
    }
}
