using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>Returns the borrower profile for the currently authenticated user. Returns null if no profile exists.</summary>
public record GetBorrowerProfileQuery : IRequest<BorrowerProfileDto?>;
