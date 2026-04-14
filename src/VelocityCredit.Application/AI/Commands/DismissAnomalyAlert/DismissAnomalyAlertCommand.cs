using MediatR;
using VelocityCredit.Application.Common;

namespace VelocityCredit.Application.AI.Commands.DismissAnomalyAlert;

/// <summary>
/// Command to dismiss an anomaly alert with a reason.
/// </summary>
public record DismissAnomalyAlertCommand(
    Guid AlertId,
    string DismissalReason
) : IRequest<Result>;
