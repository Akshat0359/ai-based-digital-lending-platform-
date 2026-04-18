using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Commands;

/// <summary>
/// Uploads a bank statement file for parsing and analysis.
/// </summary>
/// <remarks>
/// Intentionally NOT marked <c>ITransactionalCommand</c>. The handler
/// persists the <c>TransactionLog</c> audit row first and then runs parsing
/// in a separate save so that parse outcomes (success, partial, or failure)
/// are always durable — wrapping the whole handler in a single transaction
/// would roll back the audit row on parse failure, defeating that intent.
/// The handler also performs a non-idempotent <c>IPublisher.Publish</c> for
/// downstream AI orchestration; that side effect must not be re-executed
/// by an EF Core retrying execution strategy.
/// </remarks>
public record UploadTransactionLogCommand(
    string FileName,
    long FileSizeBytes,
    string ContentType,
    Stream FileStream,
    string? BankName = null
) : IRequest<Result<TransactionLogSummaryDto>>;

/// <summary>Overrides the auto-categorised category of a transaction record.</summary>
public record OverrideCategoryCommand(
    Guid TransactionRecordId,
    string NewCategory,
    string? NewSubCategory = null
) : IRequest<Result<TransactionRecordDto>>;
