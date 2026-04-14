using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.AI;

namespace VelocityCredit.Application.AI.Queries.GetAiDashboard;

/// <summary>
/// Query to get the AI dashboard data for admin users.
/// Returns model statuses, chatbot usage, and alert summary.
/// </summary>
public record GetAiDashboardQuery : IRequest<Result<AiDashboardResponseDto>>;
