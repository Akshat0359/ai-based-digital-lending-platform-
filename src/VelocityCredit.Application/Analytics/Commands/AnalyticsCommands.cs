using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Common.Behaviors;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Commands;

/// <summary>Uploads a bank statement file for parsing and analysis.</summary>
public record UploadTransactionLogCommand(
    string FileName,
    long FileSizeBytes,
    string ContentType,
    Stream FileStream,
    string? BankName = null
) : IRequest<Result<TransactionLogSummaryDto>>, ITransactionalCommand;

/// <summary>Overrides the auto-categorised category of a transaction record.</summary>
public record OverrideCategoryCommand(
    Guid TransactionRecordId,
    string NewCategory,
    string? NewSubCategory = null
) : IRequest<Result<TransactionRecordDto>>;
