using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Commands;

/// <summary>Uploads a bank statement file for parsing and analysis.</summary>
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
