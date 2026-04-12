using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Checks whether the current borrower is eligible for a specific loan product.</summary>
public record CheckProductEligibilityQuery(Guid ProductId) : IRequest<EligibilityResultDto>;
