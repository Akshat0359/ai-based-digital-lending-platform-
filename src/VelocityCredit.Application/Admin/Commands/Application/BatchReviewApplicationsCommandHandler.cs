using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Handler for <see cref="BatchReviewApplicationsCommand"/>. Iterates the
/// batch, transitions each application via the domain methods, records
/// status-history entries, and records per-item success / failure. The whole
/// batch runs inside the ambient transaction provided by
/// <c>TransactionBehaviour</c> (command is <see cref="ITransactionalCommand"/>).
/// Per-item outcomes are returned in the response DTO so the API contract
/// accurately reflects the true state of every application.
/// </summary>
public sealed class BatchReviewApplicationsCommandHandler
    : IRequestHandler<BatchReviewApplicationsCommand, Result<BatchReviewResultDto>>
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

    public async Task<Result<BatchReviewResultDto>> Handle(
        BatchReviewApplicationsCommand request, CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            return Result<BatchReviewResultDto>.Failure("At least one application is required.");
        }

        var adminUserId = _currentUser.UserId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(adminUserId))
        {
            return Result<BatchReviewResultDto>.Failure("Current admin user could not be resolved.");
        }

        var results = new List<BatchReviewItemResultDto>(request.Items.Count);
        var succeeded = 0;
        var failed = 0;

        foreach (var item in request.Items)
        {
            var (ok, error) = await TryReviewOneAsync(item, adminUserId, cancellationToken);
            if (ok)
            {
                succeeded++;
                results.Add(new BatchReviewItemResultDto
                {
                    ApplicationId = item.ApplicationId,
                    Success = true,
                });
            }
            else
            {
                failed++;
                results.Add(new BatchReviewItemResultDto
                {
                    ApplicationId = item.ApplicationId,
                    Success = false,
                    ErrorMessage = error,
                });
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Batch review complete: {Succeeded} succeeded, {Failed} failed (of {Total})",
            succeeded, failed, request.Items.Count);

        var dto = new BatchReviewResultDto
        {
            TotalRequested = request.Items.Count,
            Succeeded = succeeded,
            Failed = failed,
            Results = results,
        };

        return Result<BatchReviewResultDto>.Success(dto);
    }

    private async Task<(bool Ok, string? Error)> TryReviewOneAsync(
        BatchReviewItem item, string adminUserId, CancellationToken cancellationToken)
    {
        try
        {
            var application = await _unitOfWork.LoanApplications
                .GetByIdAsync(item.ApplicationId, cancellationToken);
            if (application is null)
            {
                _logger.LogWarning("Batch review: application {Id} not found", item.ApplicationId);
                return (false, $"Application {item.ApplicationId} not found.");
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
                _logger.LogWarning(
                    "Batch review: application {Id} in status {Status}, skipping",
                    application.Id, application.Status);
                return (false, $"Application is in status '{application.Status}' and cannot be reviewed.");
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

                case ApplicationDecision.ApproveWithConditions:
                    if (string.IsNullOrWhiteSpace(item.Conditions))
                    {
                        return (false, "Conditions are required for ApproveWithConditions.");
                    }
                    application.Approve(
                        adminUserId,
                        notes: item.Notes,
                        conditions: item.Conditions,
                        approvedAmount: null,
                        approvedTenure: null);
                    break;

                case ApplicationDecision.Reject:
                    if (string.IsNullOrWhiteSpace(item.Reason))
                    {
                        return (false, "Rejection reason is required.");
                    }
                    application.Reject(adminUserId, item.Reason!, item.Notes);
                    break;

                default:
                    return (false, $"Unsupported decision '{item.Decision}'.");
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
            return (true, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(ex,
                "Batch review: failed to apply decision for application {Id}",
                item.ApplicationId);
            return (false, ex.Message);
        }
    }
}
