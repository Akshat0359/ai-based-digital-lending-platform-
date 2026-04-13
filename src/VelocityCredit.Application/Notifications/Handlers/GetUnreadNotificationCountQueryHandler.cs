using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Notifications;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Notifications.Handlers;

/// <summary>Returns the count of unread in-app notifications for the current user.</summary>
public class GetUnreadNotificationCountQueryHandler
    : BaseCommandHandler, IRequestHandler<GetUnreadNotificationCountQuery, Result<UnreadCountDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetUnreadNotificationCountQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetUnreadNotificationCountQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UnreadCountDto>> Handle(
        GetUnreadNotificationCountQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get unread notification count");

        // Fetch all notifications and count those not yet delivered (unread)
        var (items, _) = await _unitOfWork.Notifications.GetByUserIdAsync(
            userId, 1, int.MaxValue, cancellationToken);

        var unreadCount = items.Count(n => n.Status != NotificationStatus.Sent);

        return Result<UnreadCountDto>.Success(new UnreadCountDto { Count = unreadCount });
    }
}
