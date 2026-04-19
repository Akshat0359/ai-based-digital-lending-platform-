using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Domain.Entities.Notifications;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Events;

/// <summary>
/// Subscriber for <see cref="BureauCheckCompletedEvent"/> — enqueues an
/// in-app notification so the borrower is informed that a fresh bureau
/// score is now available on their profile.
/// </summary>
/// <remarks>
/// This handler is best-effort: failures here must not surface to the
/// command caller, whose bureau-check result has already been persisted.
/// </remarks>
public sealed class NotifyBureauCheckCompletedHandler
    : INotificationHandler<BureauCheckCompletedEvent>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<NotifyBureauCheckCompletedHandler> _logger;

    public NotifyBureauCheckCompletedHandler(
        IUnitOfWork unitOfWork,
        ILogger<NotifyBureauCheckCompletedHandler> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(BureauCheckCompletedEvent notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        try
        {
            var sourceLabel = notification.Source switch
            {
                BureauScoreSource.Bureau => "your credit bureau",
                BureauScoreSource.Mock => "the demo bureau provider",
                BureauScoreSource.AdminManual => "an administrator",
                _ => "your credit bureau",
            };

            var body = $"Your credit score has just been updated to {notification.Score} by {sourceLabel}. "
                     + "Head to your financial statement page to see the details.";

            var entity = new Notification
            {
                UserId = notification.UserId,
                Channel = NotificationChannel.InApp,
                Type = NotificationType.BureauCheckCompleted,
                Subject = "Your credit score has been refreshed",
                Body = body,
                Recipient = string.Empty,
                Status = NotificationStatus.Queued,
                RelatedEntityType = "Borrower",
                RelatedEntityId = notification.BorrowerId,
            };

            await _unitOfWork.Notifications.AddAsync(entity, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to enqueue bureau-check notification for Borrower {BorrowerId}; bureau result is unaffected.",
                notification.BorrowerId);
        }
    }
}
