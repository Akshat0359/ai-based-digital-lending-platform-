using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Admin: returns the full admin-view detail of a loan application (includes all fields).</summary>
public record GetAdminApplicationDetailQuery(Guid ApplicationId) : IRequest<AdminApplicationDetailDto?>;
