using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Admin.Commands.Retry;

/// <summary>
/// Handler for <see cref="RetryNotificationCommand"/>. Resets a Failed
/// notification back to the <see cref="NotificationStatus.Queued"/> state so
/// the background notification sender (<c>NotificationSenderJob</c>) will pick
/// it up again on its next tick. The retry counter is preserved and bounded
/// by <c>Notification.MaxRetries</c>.
/// </summary>
public sealed class RetryNotificationCommandHandler
    : IRequestHandler<RetryNotificationCommand, Result<Guid>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RetryNotificationCommandHandler> _logger;

    public RetryNotificationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RetryNotificationCommandHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<Guid>> Handle(
        RetryNotificationCommand request, CancellationToken cancellationToken)
    {
        if (request.NotificationId == Guid.Empty)
        {
            return Result<Guid>.Failure("NotificationId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result<Guid>.Failure("A retry reason is required.");
        }

        var notification = await _unitOfWork.Notifications.GetByIdAsync(
            request.NotificationId, cancellationToken);
        if (notification is null)
        {
            return Result<Guid>.Failure($"Notification {request.NotificationId} not found.");
        }

        if (notification.Status != NotificationStatus.Failed)
        {
            return Result<Guid>.Failure(
                $"Only Failed notifications can be retried (current status: {notification.Status}).");
        }

        if (notification.RetryCount >= notification.MaxRetries)
        {
            return Result<Guid>.Failure(
                $"Retry limit reached ({notification.RetryCount}/{notification.MaxRetries}).");
        }

        var originalRowVersion = notification.RowVersion;

        notification.Status = NotificationStatus.Queued;
        notification.FailureReason = null;
        notification.RetryReason = request.Reason;
        if (!string.IsNullOrWhiteSpace(_currentUser.UserId)
            && Guid.TryParse(_currentUser.UserId, out var adminId))
        {
            notification.RetryInitiatedBy = adminId;
        }

        await _unitOfWork.Notifications.UpdateAsync(
            notification, originalRowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Notification {Id} requeued by admin; attempt {Count}/{Max}",
            notification.Id, notification.RetryCount, notification.MaxRetries);

        return Result<Guid>.Success(notification.Id);
    }
}
