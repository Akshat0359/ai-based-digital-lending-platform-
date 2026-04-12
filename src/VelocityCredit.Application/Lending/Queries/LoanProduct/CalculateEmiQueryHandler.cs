using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.ValueObjects;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Calculates EMI using the reducing-balance formula. Pure computation — no DB access.</summary>
public class CalculateEmiQueryHandler
    : BaseCommandHandler, IRequestHandler<CalculateEmiQuery, EmiCalculationDto>
{
    public CalculateEmiQueryHandler(
        ICurrentUser currentUser,
        ILogger<CalculateEmiQueryHandler> logger)
        : base(currentUser, logger) { }

    public Task<EmiCalculationDto> Handle(
        CalculateEmiQuery request,
        CancellationToken cancellationToken)
    {
        var calc = EmiCalculation.Calculate(
            request.Principal,
            request.InterestRatePerAnnum,
            request.TenureMonths);

        var dto = new EmiCalculationDto
        {
            PrincipalAmount = request.Principal,
            InterestRatePerAnnum = request.InterestRatePerAnnum,
            TenureMonths = request.TenureMonths,
            EmiAmount = calc.EmiAmount,
            TotalInterest = calc.TotalInterest,
            TotalPayable = calc.TotalPayable
        };

        return Task.FromResult(dto);
    }
}
