using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;

public class DismissAnomalyAlertCommandHandler
    : BaseCommandHandler, IRequestHandler<DismissAnomalyAlertCommand, Result>
{
    private readonly IUnitOfWork _unitOfWork;

    public DismissAnomalyAlertCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<DismissAnomalyAlertCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        DismissAnomalyAlertCommand request,
        CancellationToken cancellationToken)
    {
        var alert = await _unitOfWork.AnomalyAlerts
            .GetByIdAsync(request.AlertId, cancellationToken);

        if (alert is null)
            return Result.Failure("Alert not found.");

        var userId = CurrentUser.UserId;
        if (string.IsNullOrEmpty(userId))
            return Result.Failure("User not authenticated.");

        alert.Dismiss(userId, request.DismissalReason);

        await _unitOfWork.AnomalyAlerts.UpdateAsync(alert, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
