using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Notifications;

namespace VelocityCredit.Application.Notifications.Queries;

/// <summary>Returns a paged list of the current user's in-app notifications.</summary>
public record GetNotificationsQuery(
    int PageNumber,
    int PageSize
) : IRequest<Result<PagedNotificationResult>>;

/// <summary>Paged result set for notifications.</summary>
public record PagedNotificationResult(
    IReadOnlyList<NotificationDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Returns the count of unread in-app notifications for the current user.</summary>
public record GetUnreadNotificationCountQuery : IRequest<Result<UnreadCountDto>>;
