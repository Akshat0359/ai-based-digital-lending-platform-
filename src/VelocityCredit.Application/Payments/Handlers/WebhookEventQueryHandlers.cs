using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;
using VelocityCredit.Domain.Entities.Admin;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Phase 02 §10.5 — paginated list of webhook events for the admin inbox.</summary>
public class ListWebhookEventsQueryHandler
    : BaseCommandHandler, IRequestHandler<ListWebhookEventsQuery, Result<PagedWebhookEventResult>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListWebhookEventsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<ListWebhookEventsQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<PagedWebhookEventResult>> Handle(
        ListWebhookEventsQuery request,
        CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize switch
        {
            < 1 => 25,
            > 200 => 200,
            _ => request.PageSize,
        };

        var (items, total) = await _unitOfWork.WebhookEvents.ListAsync(
            request.Status,
            request.EventType,
            request.ReceivedFrom,
            request.ReceivedTo,
            pageNumber,
            pageSize,
            cancellationToken);

        var dtoItems = items.Select(ToSummary).ToList();
        return Result<PagedWebhookEventResult>.Success(
            new PagedWebhookEventResult(dtoItems, total, pageNumber, pageSize));
    }

    internal static WebhookEventSummaryDto ToSummary(WebhookEvent e) => new()
    {
        Id = e.Id,
        RazorpayEventId = e.RazorpayEventId,
        EventType = e.EventType,
        Status = e.Status,
        ReceivedAt = e.ReceivedAt,
        ProcessedAt = e.ProcessedAt,
        AttemptCount = e.AttemptCount,
        RelatedEntityType = e.RelatedEntityType,
        RelatedEntityId = e.RelatedEntityId,
    };
}

/// <summary>Phase 02 §10.5 — full detail of a single webhook event.</summary>
public class GetWebhookEventDetailQueryHandler
    : BaseCommandHandler, IRequestHandler<GetWebhookEventDetailQuery, Result<WebhookEventDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetWebhookEventDetailQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetWebhookEventDetailQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<WebhookEventDetailDto>> Handle(
        GetWebhookEventDetailQuery request,
        CancellationToken cancellationToken)
    {
        var record = await _unitOfWork.WebhookEvents.GetByIdAsync(
            request.WebhookEventId, cancellationToken);
        if (record is null)
            return Result<WebhookEventDetailDto>.Failure("Webhook event not found");

        return Result<WebhookEventDetailDto>.Success(new WebhookEventDetailDto
        {
            Id = record.Id,
            RazorpayEventId = record.RazorpayEventId,
            EventType = record.EventType,
            AccountId = record.AccountId,
            RawBody = record.RawBody,
            Signature = record.Signature,
            Status = record.Status,
            ReceivedAt = record.ReceivedAt,
            ProcessedAt = record.ProcessedAt,
            AttemptCount = record.AttemptCount,
            LastError = record.LastError,
            RelatedEntityType = record.RelatedEntityType,
            RelatedEntityId = record.RelatedEntityId,
        });
    }
}
