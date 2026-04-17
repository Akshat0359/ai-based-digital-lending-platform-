using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Handler for <see cref="BatchReviewApplicationsCommand"/>. Iterates the
/// batch, transitions each application via the domain methods, records
/// status-history entries, and records per-item success / failure. The whole
/// batch runs inside the ambient transaction provided by
/// <c>TransactionBehaviour</c> (command is <see cref="ITransactionalCommand"/>).
/// </summary>
public sealed class BatchReviewApplicationsCommandHandler
    : IRequestHandler<BatchReviewApplicationsCommand, Result<Guid>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<BatchReviewApplicationsCommandHandler> _logger;

    public BatchReviewApplicationsCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<BatchReviewApplicationsCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        BatchReviewApplicationsCommand request, CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            return Result<Guid>.Failure("At least one application is required.");
        }

        var adminUserId = _currentUser.UserId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(adminUserId))
        {
            return Result<Guid>.Failure("Current admin user could not be resolved.");
        }

        var batchId = Guid.NewGuid();
        var succeeded = 0;
        var failed = 0;

        foreach (var item in request.Items)
        {
            try
            {
                var application = await _unitOfWork.LoanApplications
                    .GetByIdAsync(item.ApplicationId, cancellationToken);
                if (application is null)
                {
                    failed++;
                    _logger.LogWarning("Batch review: application {Id} not found", item.ApplicationId);
                    continue;
                }

                // Auto-pick up if still Submitted so the Approve/Reject transition is legal.
                if (application.Status == ApplicationStatus.Submitted)
                {
                    var originalRv = application.RowVersion;
                    application.PickUpForReview(adminUserId);
                    await _unitOfWork.ApplicationStatusHistory.AddAsync(
                        ApplicationStatusHistory.Create(
                            application.Id,
                            ApplicationStatus.Submitted,
                            ApplicationStatus.UnderReview,
                            adminUserId,
                            "Auto-picked by batch review"),
                        cancellationToken);
                    await _unitOfWork.LoanApplications.UpdateAsync(application, originalRv, cancellationToken);
                }

                if (application.Status != ApplicationStatus.UnderReview)
                {
                    failed++;
                    _logger.LogWarning(
                        "Batch review: application {Id} in status {Status}, skipping",
                        application.Id, application.Status);
                    continue;
                }

                var rv = application.RowVersion;
                var from = application.Status;

                switch (item.Decision)
                {
                    case ApplicationDecision.Approve:
                        application.Approve(
                            adminUserId,
                            notes: item.Notes,
                            conditions: null,
                            approvedAmount: null,
                            approvedTenure: null);
                        break;

                    case ApplicationDecision.Reject:
                        if (string.IsNullOrWhiteSpace(item.Reason))
                        {
                            failed++;
                            continue;
                        }
                        application.Reject(adminUserId, item.Reason!, item.Notes);
                        break;

                    default:
                        failed++;
                        continue;
                }

                await _unitOfWork.ApplicationStatusHistory.AddAsync(
                    ApplicationStatusHistory.Create(
                        application.Id,
                        from,
                        application.Status,
                        adminUserId,
                        item.Notes),
                    cancellationToken);

                await _unitOfWork.LoanApplications.UpdateAsync(application, rv, cancellationToken);
                succeeded++;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                failed++;
                _logger.LogWarning(ex,
                    "Batch review: failed to apply decision for application {Id}",
                    item.ApplicationId);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Batch review {BatchId} complete: {Succeeded} succeeded, {Failed} failed (of {Total})",
            batchId, succeeded, failed, request.Items.Count);

        return Result<Guid>.Success(batchId);
    }
}
