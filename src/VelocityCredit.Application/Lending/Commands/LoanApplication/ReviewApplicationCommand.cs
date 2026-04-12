using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Admin: approves or rejects an application under review.</summary>
public record ReviewApplicationCommand(
    Guid ApplicationId,
    bool Approve,
    string? Notes,
    string? RejectionReason,
    decimal? ApprovedAmount,
    int? ApprovedTenureMonths,
    string? ApprovalConditions
) : IRequest<Result<LoanApplicationDetailDto>>;
