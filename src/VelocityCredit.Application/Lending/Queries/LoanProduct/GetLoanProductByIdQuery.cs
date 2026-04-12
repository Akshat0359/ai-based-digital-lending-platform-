using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Returns a single loan product by ID. Returns null if not found.</summary>
public record GetLoanProductByIdQuery(Guid ProductId) : IRequest<LoanProductDto?>;
