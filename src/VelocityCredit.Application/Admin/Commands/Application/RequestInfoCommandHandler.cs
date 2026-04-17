using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Admin;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Entities.Notifications;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Application;

/// <summary>
/// Handler for <see cref="RequestInfoCommand"/>. Queues an in-app notification
/// for the applicant listing the requested documents, records the request on
/// the application (via <c>ReviewNotes</c>), and ensures the application is in
/// <c>UnderReview</c> so the admin UI shows it as awaiting applicant response.
/// </summary>
public sealed class RequestInfoCommandHandler
    : IRequestHandler<RequestInfoCommand, Result<RequestInfoResultDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RequestInfoCommandHandler> _logger;

    public RequestInfoCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RequestInfoCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<RequestInfoResultDto>> Handle(
        RequestInfoCommand request, CancellationToken cancellationToken)
    {
        if (request.ApplicationId == Guid.Empty)
        {
            return Result<RequestInfoResultDto>.Failure("ApplicationId is required.");
        }

        if (request.RequestedDocumentTypes is null || request.RequestedDocumentTypes.Count == 0)
        {
            return Result<RequestInfoResultDto>.Failure(
                "At least one document type must be requested.");
        }

        if (request.ResponseDeadlineDays < 1 || request.ResponseDeadlineDays > 30)
        {
            return Result<RequestInfoResultDto>.Failure(
                "ResponseDeadlineDays must be between 1 and 30.");
        }

        var adminUserId = _currentUser.UserId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(adminUserId))
        {
            return Result<RequestInfoResultDto>.Failure(
                "Current admin user could not be resolved.");
        }

        var application = await _unitOfWork.LoanApplications
            .GetByIdAsync(request.ApplicationId, cancellationToken);
        if (application is null)
        {
            return Result<RequestInfoResultDto>.Failure(
                $"Application {request.ApplicationId} not found.");
        }

        if (application.Status != ApplicationStatus.Submitted
            && application.Status != ApplicationStatus.UnderReview)
        {
            return Result<RequestInfoResultDto>.Failure(
                $"Cannot request info for application in status '{application.Status}'.");
        }

        var originalRowVersion = application.RowVersion;

        // Ensure UnderReview so the application keeps showing up in admin queues.
        if (application.Status == ApplicationStatus.Submitted)
        {
            var from = application.Status;
            application.PickUpForReview(adminUserId);
            await _unitOfWork.ApplicationStatusHistory.AddAsync(
                ApplicationStatusHistory.Create(
                    application.Id, from, application.Status, adminUserId,
                    "Picked up to request more info"),
                cancellationToken);
        }

        var documentList = string.Join(", ", request.RequestedDocumentTypes);
        var deadline = DateTime.UtcNow.AddDays(request.ResponseDeadlineDays);
        var note = $"[RequestInfo] {DateTime.UtcNow:O} by {adminUserId}: "
            + $"requested {documentList}; deadline {deadline:O}"
            + (string.IsNullOrWhiteSpace(request.Message) ? string.Empty : $"; msg: {request.Message}");

        application.ReviewNotes = string.IsNullOrWhiteSpace(application.ReviewNotes)
            ? note
            : $"{application.ReviewNotes}\n{note}";

        await _unitOfWork.LoanApplications.UpdateAsync(application, originalRowVersion, cancellationToken);

        // Best-effort: queue an in-app notification so the applicant sees the request.
        // Only send when we can resolve an actual ApplicationUser id — never fall
        // back to BorrowerId (entity key, NOT an ApplicationUser id) as that would
        // target the wrong user / an invalid user.
        var notificationSent = false;
        Guid? resolvedUserId = application.Borrower?.UserId;
        if (resolvedUserId is null)
        {
            var borrower = await _unitOfWork.Borrowers.GetByIdAsync(application.BorrowerId, cancellationToken);
            resolvedUserId = borrower?.UserId;
        }

        if (resolvedUserId is Guid userId && userId != Guid.Empty)
        {
            await TryQueueNotificationAsync(application, documentList, deadline, userId, cancellationToken);
            notificationSent = true;
        }
        else
        {
            _logger.LogWarning(
                "Skipping request-info notification for application {ApplicationId}: no borrower user id could be resolved.",
                application.Id);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Admin {AdminId} requested {Count} document(s) for application {Id}; deadline {Deadline}",
            adminUserId, request.RequestedDocumentTypes.Count, application.Id, deadline);

        var dto = new RequestInfoResultDto
        {
            ApplicationId = application.Id,
            NewStatus = application.Status,
            RequestedDocuments = [.. request.RequestedDocumentTypes],
            ResponseDeadline = deadline,
            NotificationSent = notificationSent,
        };

        return Result<RequestInfoResultDto>.Success(dto);
    }

    private async Task TryQueueNotificationAsync(
        LoanApplication application,
        string documentList,
        DateTime deadline,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var body = $"Additional documents are required for your loan application {application.ApplicationNumber}. "
            + $"Please upload the following by {deadline:yyyy-MM-dd}: {documentList}.";

        var notification = new Notification
        {
            UserId = userId,
            Channel = NotificationChannel.InApp,
            // NotificationType has no dedicated "application update" value in the
            // current enum — fall back to default; RelatedEntityType/Id carry the
            // linkage so the in-app UI can render it correctly.
            Subject = "Additional information requested",
            Body = body,
            Recipient = application.Borrower?.Email ?? string.Empty,
            Status = NotificationStatus.Queued,
            RelatedEntityType = "LoanApplication",
            RelatedEntityId = application.Id,
        };

        await _unitOfWork.Notifications.AddAsync(notification, cancellationToken);
    }
}
