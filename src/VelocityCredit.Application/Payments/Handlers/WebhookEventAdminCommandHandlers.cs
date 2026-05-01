using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Commands;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>
/// Admin-driven retry of a previously-failed webhook delivery. Phase 02 §10.5.
/// </summary>
public class RetryWebhookEventCommandHandler
    : BaseCommandHandler, IRequestHandler<RetryWebhookEventCommand, Result>
{
    private readonly IWebhookDispatcher _dispatcher;

    public RetryWebhookEventCommandHandler(
        IWebhookDispatcher dispatcher,
        ICurrentUser currentUser,
        ILogger<RetryWebhookEventCommandHandler> logger)
        : base(currentUser, logger)
    {
        _dispatcher = dispatcher;
    }

    public async Task<Result> Handle(
        RetryWebhookEventCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("retry webhook event");

        Logger.LogInformation(
            "Admin {UserId} retrying webhook event {WebhookEventId}",
            CurrentUser.UserId ?? "<unknown>",
            request.WebhookEventId);

        return await _dispatcher.RetryAsync(request.WebhookEventId, cancellationToken);
    }
}

/// <summary>
/// Force-marks a failed webhook event as <c>Skipped</c> with an audit note,
/// bypassing the dispatcher. Used when the admin decides the failure cannot
/// or need not be retried (e.g. the underlying domain row was deleted).
/// Phase 02 §10.5.
/// </summary>
public class MarkWebhookEventResolvedCommandHandler
    : BaseCommandHandler, IRequestHandler<MarkWebhookEventResolvedCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;

    public MarkWebhookEventResolvedCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<MarkWebhookEventResolvedCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        MarkWebhookEventResolvedCommand request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("resolve webhook event");

        if (string.IsNullOrWhiteSpace(request.Note))
            return Result.Failure("Audit note is required");

        var record = await _unitOfWork.WebhookEvents.GetByIdAsync(
            request.WebhookEventId, cancellationToken);
        if (record is null)
            return Result.Failure("Webhook event not found");

        try
        {
            record.MarkSkipped(
                $"Resolved by {CurrentUser.UserId ?? "<unknown>"}: {request.Note}",
                DateTime.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(ex.Message);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Admin {UserId} marked webhook event {WebhookEventId} as resolved: {Note}",
            CurrentUser.UserId ?? "<unknown>",
            record.Id,
            request.Note);

        return Result.Success();
    }
}
