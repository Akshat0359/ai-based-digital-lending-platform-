using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Events;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Abstractions;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>
/// Handles <see cref="RunBureauCheckCommand"/>:
/// <list type="number">
///   <item>Ownership + preconditions (PAN populated, KYC at least Submitted)</item>
///   <item>Optimistic cache short-circuit when an unexpired score exists and <c>Force=false</c></item>
///   <item>Per-borrower lock acquired before any provider call; cache re-checked inside the lock so
///         a second concurrent caller sees the first caller's just-written score and short-circuits
///         without paying for a duplicate provider hit</item>
///   <item>Single call to <see cref="IBureauService"/> (no retry loop — the provider decides retry semantics)</item>
///   <item>Success: <c>Borrower.ApplyBureauScore</c> + append success history row + publish <see cref="BureauCheckCompletedEvent"/></item>
///   <item>Failure: append failure history row; borrower state unchanged</item>
/// </list>
/// <para>
/// The handler is deliberately NOT marked <see cref="ITransactionalCommand"/>.
/// The external provider call is non-idempotent (a real bureau hit costs
/// money and burns an inquiry quota), so wrapping the handler in an EF
/// execution strategy that could retry it is unsafe. Instead we batch the
/// borrower update + history row into a single <c>SaveChangesAsync</c>,
/// which SQL Server treats as an implicit transaction, giving us atomicity
/// without retry re-execution.
/// </para>
/// </summary>
public class RunBureauCheckCommandHandler
    : BaseCommandHandler, IRequestHandler<RunBureauCheckCommand, Result<BureauCheckResultDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IBureauService _bureauService;
    private readonly IPublisher _publisher;
    private readonly ITimeProvider _timeProvider;
    private readonly IBureauCheckLock _bureauCheckLock;

    public RunBureauCheckCommandHandler(
        IUnitOfWork unitOfWork,
        IBureauService bureauService,
        IPublisher publisher,
        ITimeProvider timeProvider,
        IBureauCheckLock bureauCheckLock,
        ICurrentUser currentUser,
        ILogger<RunBureauCheckCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _bureauService = bureauService;
        _publisher = publisher;
        _timeProvider = timeProvider;
        _bureauCheckLock = bureauCheckLock;
    }

    public async Task<Result<BureauCheckResultDto>> Handle(
        RunBureauCheckCommand request,
        CancellationToken cancellationToken)
    {
        // 1. Ownership — resolve target borrower. Non-admin callers may only
        //    operate on their own borrower row. Admin callers go through an
        //    admin endpoint that sets AllowAnyBorrower=true.
        var borrower = request.AllowAnyBorrower
            ? await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, cancellationToken)
            : await LoadOwnBorrowerAsync(request.BorrowerId, cancellationToken);

        if (borrower is null)
            return Result<BureauCheckResultDto>.Failure("Borrower not found.");

        // 2. Preconditions — PAN is the bureau lookup key; KYC must be at
        //    least Submitted so the PAN/name/DoB triplet has been reviewed
        //    by the borrower. Allow Verified too.
        if (string.IsNullOrWhiteSpace(borrower.PanNumber))
            return Result<BureauCheckResultDto>.Failure(
                "PAN number is required before a bureau check can run. Please complete your profile.");

        if (borrower.KycStatus != KycStatus.Submitted
            && borrower.KycStatus != KycStatus.Verified)
        {
            return Result<BureauCheckResultDto>.Failure(
                "Please submit your KYC before running a bureau check.");
        }

        var nowUtc = _timeProvider.UtcNow;

        // 3. Optimistic cache short-circuit — bureau calls are expensive
        //    and metered. If the stored score is still within its validity
        //    window and the caller did not explicitly force a refresh,
        //    return it as-is without acquiring the per-borrower lock.
        if (!request.Force && borrower.HasValidBureauScore(nowUtc))
        {
            Logger.LogInformation(
                "Bureau-check cache hit for Borrower {BorrowerId}; skipping provider call.",
                borrower.Id);

            return Result<BureauCheckResultDto>.Success(MapCached(borrower));
        }

        // 4. Serialise per-borrower before touching the provider. Two
        //    near-simultaneous requests for the same borrower would
        //    otherwise both pass the cache gate above and both hit the
        //    provider — exactly the costly, non-idempotent duplicate call
        //    this feature is meant to avoid.
        await using var _lease = await _bureauCheckLock
            .AcquireAsync(borrower.Id, cancellationToken)
            .ConfigureAwait(false);

        // 4a. Re-load the borrower inside the lock: a concurrent caller
        //     that won the race may have already written a fresh score.
        //     We must see that write before deciding to contact the
        //     provider again.
        borrower = request.AllowAnyBorrower
            ? await _unitOfWork.Borrowers.GetByIdAsync(borrower.Id, cancellationToken)
              ?? borrower
            : await _unitOfWork.Borrowers.GetByUserIdAsync(borrower.UserId, cancellationToken)
              ?? borrower;

        if (!request.Force && borrower.HasValidBureauScore(nowUtc))
        {
            Logger.LogInformation(
                "Bureau-check deduplicated for Borrower {BorrowerId}; concurrent request already refreshed the score.",
                borrower.Id);

            return Result<BureauCheckResultDto>.Success(MapCached(borrower));
        }

        // 5. Contact provider.
        BureauCheckResult providerResult;
        try
        {
            providerResult = await _bureauService.FetchScoreAsync(
                new BureauCheckRequest(
                    BorrowerId: borrower.Id,
                    PanNumber: borrower.PanNumber,
                    FullName: $"{borrower.FirstName} {borrower.LastName}".Trim(),
                    DateOfBirth: borrower.DateOfBirth,
                    MobileNumber: borrower.PhoneNumber),
                cancellationToken);
        }
        catch (BureauCheckException ex)
        {
            await AppendFailureHistoryAsync(borrower.Id, ex, nowUtc, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            Logger.LogWarning(ex,
                "Bureau check failed for Borrower {BorrowerId}: {Reason} - {Message}",
                borrower.Id, ex.Reason, ex.Message);

            return Result<BureauCheckResultDto>.Failure(
                DescribeFailure(ex.Reason, ex.Message));
        }

        // 5. Validate provider payload. A provider returning an out-of-band
        //    score is treated as a failure (invalid contract).
        if (providerResult.Score < Domain.Entities.Lending.Borrower.MinCibilScore
            || providerResult.Score > Domain.Entities.Lending.Borrower.MaxCibilScore)
        {
            var reason = BureauCheckFailureReason.InvalidScore;
            var message = $"Provider returned an invalid score ({providerResult.Score}); expected 300-900.";

            await _unitOfWork.BureauCheckHistory.AddAsync(
                BureauCheckHistory.ForFailure(
                    borrower.Id,
                    providerResult.Source,
                    reason,
                    message,
                    attemptedAtUtc: nowUtc,
                    rawResponseJson: providerResult.RawResponseJson),
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            Logger.LogWarning(
                "Bureau check returned invalid score {Score} for Borrower {BorrowerId}",
                providerResult.Score, borrower.Id);

            return Result<BureauCheckResultDto>.Failure(DescribeFailure(reason, message));
        }

        // 6. Apply the score to the borrower aggregate (domain method keeps
        //    all four provenance fields in sync).
        var originalRowVersion = borrower.RowVersion;
        borrower.ApplyBureauScore(
            providerResult.Score,
            providerResult.Source,
            providerResult.CheckedAtUtc,
            providerResult.Validity,
            providerResult.ProviderReference);

        await _unitOfWork.Borrowers.UpdateAsync(borrower, originalRowVersion, cancellationToken);

        // 7. Append success history row in the same SaveChanges batch so the
        //    audit row and the borrower mutation are atomic.
        await _unitOfWork.BureauCheckHistory.AddAsync(
            BureauCheckHistory.ForSuccess(borrower.Id, providerResult),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Bureau check completed for Borrower {BorrowerId}: Score={Score} Source={Source} Provider={ProviderReference}",
            borrower.Id, providerResult.Score, providerResult.Source, providerResult.ProviderReference);

        // 8. Publish the completion event. Subscribers (notifications,
        //    dashboards) run best-effort; their failures must not surface to
        //    the caller whose audit row is already persisted.
        try
        {
            await _publisher.Publish(
                new BureauCheckCompletedEvent(
                    BorrowerId: borrower.Id,
                    UserId: borrower.UserId,
                    Score: providerResult.Score,
                    Source: providerResult.Source,
                    CheckedAtUtc: providerResult.CheckedAtUtc),
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex,
                "Publishing BureauCheckCompletedEvent for Borrower {BorrowerId} failed; score already persisted.",
                borrower.Id);
        }

        return Result<BureauCheckResultDto>.Success(new BureauCheckResultDto
        {
            BorrowerId = borrower.Id,
            Score = providerResult.Score,
            Source = providerResult.Source,
            CheckedAt = new DateTimeOffset(ToUtc(providerResult.CheckedAtUtc), TimeSpan.Zero),
            ExpiresAt = new DateTimeOffset(ToUtc(providerResult.CheckedAtUtc).Add(providerResult.Validity), TimeSpan.Zero),
            ProviderReference = providerResult.ProviderReference,
            FromCache = false,
        });
    }

    private async Task<Domain.Entities.Lending.Borrower?> LoadOwnBorrowerAsync(
        Guid requestedBorrowerId, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("run bureau check");
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || borrower.Id != requestedBorrowerId)
            return null;
        return borrower;
    }

    private async Task AppendFailureHistoryAsync(
        Guid borrowerId,
        BureauCheckException ex,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        // Keep a defensive shape — provider name isn't reliably known on
        // failure, so we attribute the attempt to the configured provider
        // family (Bureau) unless the exception carried a SimulatedFailure
        // marker (which only the mock raises).
        var source = ex.Reason == BureauCheckFailureReason.SimulatedFailure
            ? BureauScoreSource.Mock
            : BureauScoreSource.Bureau;

        await _unitOfWork.BureauCheckHistory.AddAsync(
            BureauCheckHistory.ForFailure(
                borrowerId,
                source,
                ex.Reason,
                ex.Message,
                attemptedAtUtc: nowUtc,
                rawResponseJson: null),
            cancellationToken);
    }

    private static BureauCheckResultDto MapCached(Domain.Entities.Lending.Borrower borrower)
    {
        // HasValidBureauScore already guarantees these are non-null.
        return new BureauCheckResultDto
        {
            BorrowerId = borrower.Id,
            Score = borrower.CibilScore!.Value,
            Source = borrower.CibilScoreSource!.Value,
            CheckedAt = new DateTimeOffset(ToUtc(borrower.CibilScoreCheckedAtUtc!.Value), TimeSpan.Zero),
            ExpiresAt = new DateTimeOffset(ToUtc(borrower.CibilScoreExpiresAtUtc!.Value), TimeSpan.Zero),
            ProviderReference = borrower.CibilScoreProviderReference,
            FromCache = true,
        };
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    private static string DescribeFailure(BureauCheckFailureReason reason, string providerMessage) => reason switch
    {
        BureauCheckFailureReason.ProviderUnavailable =>
            "The credit bureau is temporarily unavailable. Please try again in a few minutes.",
        BureauCheckFailureReason.ProviderAuthFailure =>
            "We could not authenticate with the credit bureau. Please contact support.",
        BureauCheckFailureReason.RateLimited =>
            "Too many bureau checks recently. Please wait a few minutes before trying again.",
        BureauCheckFailureReason.NoRecordFound =>
            "The credit bureau has no record for your PAN. Please verify your profile details.",
        BureauCheckFailureReason.ProviderContractError =>
            "The credit bureau returned an unexpected response. Please try again shortly.",
        BureauCheckFailureReason.InvalidScore =>
            "The credit bureau returned an invalid score. Please try again shortly.",
        BureauCheckFailureReason.SimulatedFailure =>
            $"Simulated bureau failure (demo): {providerMessage}",
        _ => "Bureau check failed. Please try again shortly.",
    };
}
