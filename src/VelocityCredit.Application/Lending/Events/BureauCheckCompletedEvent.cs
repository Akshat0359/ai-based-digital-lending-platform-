using MediatR;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Events;

/// <summary>
/// Published by <c>RunBureauCheckCommandHandler</c> after a bureau score
/// has been successfully fetched and persisted on the borrower.
/// Cache-hits (no provider call) do NOT publish this event.
/// </summary>
/// <param name="BorrowerId">The borrower whose bureau score was updated.</param>
/// <param name="UserId">The owning user id, for user-scoped notifications / push routing.</param>
/// <param name="Score">The freshly persisted score.</param>
/// <param name="Source">Where the score came from.</param>
/// <param name="CheckedAtUtc">When the bureau produced it.</param>
public sealed record BureauCheckCompletedEvent(
    Guid BorrowerId,
    Guid UserId,
    int Score,
    BureauScoreSource Source,
    DateTime CheckedAtUtc
) : INotification;
