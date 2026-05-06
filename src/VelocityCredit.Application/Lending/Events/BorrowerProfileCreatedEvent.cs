using MediatR;

namespace VelocityCredit.Application.Lending.Events;

/// <summary>
/// Domain event published after
/// <see cref="Commands.Borrower.CreateBorrowerProfileCommandHandler"/>
/// successfully persists a new borrower profile.
///
/// Subscribers use this event to kick off best-effort cross-module side
/// effects that should run as soon as the borrower's identity (notably the
/// PAN) becomes known — e.g. an automatic bureau / CIBIL pull so the
/// borrower's score is already cached by the time they reach the dashboard
/// or upload a bank statement.
/// </summary>
/// <param name="BorrowerId">The id of the newly created borrower aggregate.</param>
/// <param name="UserId">The owning application user id.</param>
/// <param name="HasPanNumber">
/// True if the created borrower has a non-empty PAN. Subscribers that depend
/// on PAN (such as bureau checks) can short-circuit when this is false
/// without having to reload the borrower.
/// </param>
public sealed record BorrowerProfileCreatedEvent(
    Guid BorrowerId,
    Guid UserId,
    bool HasPanNumber
) : INotification;
