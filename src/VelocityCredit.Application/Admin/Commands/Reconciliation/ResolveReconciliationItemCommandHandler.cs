using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;

namespace VelocityCredit.Application.Admin.Commands.Reconciliation;

/// <summary>
/// Handler for <see cref="ResolveReconciliationItemCommand"/>. Transitions a
/// single reconciliation line item from <c>Pending</c> to a terminal resolution
/// (Accepted, Rejected, or WrittenOff) via the domain method
/// <c>ReconciliationItem.Resolve</c>. The command is wrapped in a transaction
/// by <c>TransactionBehaviour</c>. Returns the authoritative persisted state
/// so API responses never diverge from what was saved.
/// </summary>
public sealed class ResolveReconciliationItemCommandHandler
    : IRequestHandler<ResolveReconciliationItemCommand, Result<ResolveReconciliationItemResultDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ResolveReconciliationItemCommandHandler> _logger;

    public ResolveReconciliationItemCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ResolveReconciliationItemCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<ResolveReconciliationItemResultDto>> Handle(
        ResolveReconciliationItemCommand request, CancellationToken cancellationToken)
    {
        if (request.ItemId == Guid.Empty)
        {
            return Result<ResolveReconciliationItemResultDto>.Failure("ItemId is required.");
        }

        if (string.IsNullOrWhiteSpace(_currentUser.UserId)
            || !Guid.TryParse(_currentUser.UserId, out var adminId))
        {
            return Result<ResolveReconciliationItemResultDto>.Failure(
                "Current admin user could not be resolved.");
        }

        var item = await _unitOfWork.ReconciliationItems.GetByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
        {
            return Result<ResolveReconciliationItemResultDto>.Failure(
                $"Reconciliation item {request.ItemId} not found.");
        }

        var originalRowVersion = item.RowVersion;

        try
        {
            item.Resolve(request.Resolution, adminId, request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result<ResolveReconciliationItemResultDto>.Failure(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Result<ResolveReconciliationItemResultDto>.Failure(ex.Message);
        }

        await _unitOfWork.ReconciliationItems.UpdateAsync(item, originalRowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Reconciliation item {ItemId} resolved as {Resolution} by admin {AdminId}",
            item.Id, request.Resolution, adminId);

        // Build the response from the persisted entity state, not the incoming
        // request, so the caller sees the real MatchStatus / Resolution /
        // ResolvedBy / ResolvedAt values.
        var dto = new ResolveReconciliationItemResultDto
        {
            Id = item.Id,
            MatchStatus = item.MatchStatus,
            Resolution = item.Resolution,
            ResolvedBy = (item.ResolvedBy ?? adminId).ToString(),
            ResolvedAt = (item.ResolvedAt ?? DateTimeOffset.UtcNow).UtcDateTime,
            Notes = item.ResolutionNotes,
        };

        return Result<ResolveReconciliationItemResultDto>.Success(dto);
    }
}
