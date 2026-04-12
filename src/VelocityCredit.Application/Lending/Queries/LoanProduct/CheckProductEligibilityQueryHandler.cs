using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Checks whether the current borrower meets the eligibility criteria for a loan product.</summary>
public class CheckProductEligibilityQueryHandler
    : BaseCommandHandler, IRequestHandler<CheckProductEligibilityQuery, EligibilityResultDto>
{
    private readonly IUnitOfWork _unitOfWork;

    public CheckProductEligibilityQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<CheckProductEligibilityQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<EligibilityResultDto> Handle(
        CheckProductEligibilityQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("check product eligibility");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return new EligibilityResultDto
            {
                IsEligible = false,
                Reasons = ["Borrower profile not found. Please create your profile first."]
            };

        var product = await _unitOfWork.LoanProducts.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
            return new EligibilityResultDto
            {
                IsEligible = false,
                Reasons = ["Loan product not found."]
            };

        if (!product.IsActive)
            return new EligibilityResultDto
            {
                IsEligible = false,
                Reasons = ["This loan product is no longer available."]
            };

        var (isEligible, reasons) = product.IsEligible(borrower);

        // If eligible, provide an EMI estimate at max eligible amount
        decimal proposedEmi = 0m;
        decimal totalInterest = 0m;
        decimal totalPayable = 0m;
        if (isEligible)
        {
            var calc = Domain.ValueObjects.EmiCalculation.Calculate(
                product.MaxAmount, product.InterestRatePerAnnum, product.MaxTenureMonths);
            proposedEmi = calc.EmiAmount;
            totalInterest = calc.TotalInterest;
            totalPayable = calc.TotalPayable;
        }

        return new EligibilityResultDto
        {
            IsEligible = isEligible,
            Reasons = reasons,
            DtiRatio = borrower.MonthlyIncome > 0
                ? (borrower.ExistingEmiAmount + proposedEmi) / borrower.MonthlyIncome
                : 0m,
            ProposedEmi = proposedEmi
        };
    }
}
