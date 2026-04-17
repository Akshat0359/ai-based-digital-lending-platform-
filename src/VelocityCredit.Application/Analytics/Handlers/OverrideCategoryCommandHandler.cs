using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;
using VelocityCredit.Domain.Entities.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>
/// Overrides the auto-categorised category of a transaction record and, to
/// keep downstream analytics in sync, regenerates the parent financial
/// statement in the same unit of work. Part of the orchestration-based design
/// that connects log analysis to smart financial statements (see GAP_02 §2.2).
/// </summary>
public class OverrideCategoryCommandHandler
    : BaseCommandHandler, IRequestHandler<OverrideCategoryCommand, Result<TransactionRecordDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public OverrideCategoryCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<OverrideCategoryCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<TransactionRecordDto>> Handle(
        OverrideCategoryCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("override transaction category");

        var record = await _unitOfWork.TransactionRecords.GetByIdAsync(
            request.TransactionRecordId, cancellationToken);

        if (record is null)
            return Result<TransactionRecordDto>.Failure("Transaction record not found.");

        var originalRowVersion = record.RowVersion;
        record.OverrideCategory(request.NewCategory, request.NewSubCategory);

        await _unitOfWork.TransactionRecords.UpdateAsync(record, originalRowVersion, cancellationToken);

        await RegenerateStatementAsync(record.TransactionLogId, record, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Category overridden for transaction record {RecordId} to {Category} and statement regenerated",
            request.TransactionRecordId, request.NewCategory);

        return Result<TransactionRecordDto>.Success(record.ToDto());
    }

    /// <summary>
    /// Recomputes all aggregates on the financial statement for the supplied
    /// transaction log. Safe no-op when no statement has been generated yet
    /// (e.g., partial-parse failures left the statement empty).
    /// </summary>
    private async Task RegenerateStatementAsync(
        Guid transactionLogId,
        TransactionRecord editedRecord,
        CancellationToken cancellationToken)
    {
        var statement = await _unitOfWork.FinancialStatements
            .GetByTransactionLogIdAsync(transactionLogId, cancellationToken);

        if (statement is null)
        {
            Logger.LogDebug(
                "No financial statement found for log {TransactionLogId}; skipping regeneration",
                transactionLogId);
            return;
        }

        var records = await _unitOfWork.TransactionRecords
            .GetAllByLogIdAsync(transactionLogId, cancellationToken);

        // The just-edited record is still being tracked by EF with the new
        // override value but the no-tracking read above returns the stale
        // database copy. Replace it with the tracked instance so regeneration
        // sees the latest effective category.
        var materialized = records
            .Select(r => r.Id == editedRecord.Id ? editedRecord : r)
            .ToList();

        var originalRowVersion = statement.RowVersion;
        FinancialStatementGenerator.Regenerate(statement, materialized);
        await _unitOfWork.FinancialStatements
            .UpdateAsync(statement, originalRowVersion, cancellationToken);
    }
}
