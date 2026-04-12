using MediatR;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Calculates EMI for given principal, rate, and tenure. No auth required — public endpoint.</summary>
public record CalculateEmiQuery(
    decimal Principal,
    decimal InterestRatePerAnnum,
    int TenureMonths
) : IRequest<EmiCalculationDto>;
