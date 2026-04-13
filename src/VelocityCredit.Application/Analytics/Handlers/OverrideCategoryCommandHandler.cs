using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Analytics.Commands;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Analytics;

namespace VelocityCredit.Application.Analytics.Handlers;

/// <summary>Overrides the auto-categorised category of a transaction record.</summary>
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Category overridden for transaction record {RecordId} to {Category}",
            request.TransactionRecordId, request.NewCategory);

        return Result<TransactionRecordDto>.Success(record.ToDto());
    }
}
