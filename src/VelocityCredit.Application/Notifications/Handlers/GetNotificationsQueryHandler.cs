using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Notifications.Queries;
using VelocityCredit.Contracts.Notifications;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Notifications.Handlers;

/// <summary>Returns a paged list of in-app notifications for the current user.</summary>
public class GetNotificationsQueryHandler
    : BaseCommandHandler, IRequestHandler<GetNotificationsQuery, Result<PagedNotificationResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetNotificationsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetNotificationsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedNotificationResult>> Handle(
        GetNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get notifications");

        var (items, totalCount) = await _unitOfWork.Notifications.GetByUserIdAsync(
            userId, request.PageNumber, request.PageSize, cancellationToken);

        var dtos = items.Select(n => new NotificationDto
        {
            Id = n.Id,
            Type = n.Type,
            Channel = n.Channel,
            Subject = n.Subject,
            Body = n.Body,
            IsRead = n.Status == NotificationStatus.Sent,
            CreatedAtUtc = n.CreatedAtUtc,
            RelatedEntityType = n.RelatedEntityType,
            RelatedEntityId = n.RelatedEntityId
        }).ToList();

        return Result<PagedNotificationResult>.Success(
            new PagedNotificationResult(dtos, totalCount, request.PageNumber, request.PageSize));
    }
}
