using MediatR;

namespace VelocityCredit.Application.Analytics.Events;

/// <summary>
/// Domain event published after <see cref="Handlers.UploadTransactionLogCommandHandler"/>
/// finishes parsing a bank statement and persisting its transaction log,
/// records, and generated financial statement.
///
/// Subscribers use this event to kick off cross-module orchestration:
/// <list type="bullet">
///   <item>Automatic anomaly detection on newly parsed transactions</item>
///   <item>Automatic financial health classification using the fresh statement</item>
///   <item>Dashboard / notification side-effects</item>
/// </list>
/// See <c>docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md §3.2</c>.
/// </summary>
public sealed record TransactionLogParsedEvent(
    Guid TransactionLogId,
    Guid UserId,
    Guid? BorrowerId,
    int RecordCount,
    Guid? FinancialStatementId
) : INotification;
