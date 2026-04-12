using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Common;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>
/// Calculates the foreclosure quote for an Active loan.
/// Includes outstanding principal, accrued interest, and prepayment penalty from the product.
/// </summary>
public class InitiateForeclosureCommandHandler
    : BaseCommandHandler, IRequestHandler<InitiateForeclosureCommand, Result<ForeclosureQuoteDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public InitiateForeclosureCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<InitiateForeclosureCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ForeclosureQuoteDto>> Handle(
        InitiateForeclosureCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("initiate foreclosure");

        var loan = await _unitOfWork.Loans.GetByIdAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return Result<ForeclosureQuoteDto>.Failure("Loan not found.");

        // Ownership check
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || loan.BorrowerId != borrower.Id)
            return Result<ForeclosureQuoteDto>.Failure("Access denied.");

        // Fetch product to get prepayment penalty percentage
        var product = await _unitOfWork.LoanProducts.GetByIdAsync(loan.LoanProductId, cancellationToken);
        if (product is null)
            return Result<ForeclosureQuoteDto>.Failure("Loan product not found.");

        try
        {
            var foreclosureDate = DateOnly.FromDateTime(DateTime.UtcNow);
            var (totalAmount, _) = loan.Foreclose(foreclosureDate);

            // Apply product penalty on outstanding principal
            decimal penalty = MoneyConstants.Round(
                loan.OutstandingPrincipal * product.PrepaymentPenaltyPercent / 100m);
            decimal totalWithPenalty = MoneyConstants.Round(totalAmount + penalty);

            // Store the quote on the loan record
            loan.ForeclosurePenalty = penalty;
            loan.ForeclosureAmount = totalWithPenalty;

            await _unitOfWork.Loans.UpdateAsync(loan, loan.RowVersion, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            Logger.LogInformation(
                "Foreclosure quote generated for Loan {LoanNumber}: ₹{Total} (penalty ₹{Penalty})",
                loan.LoanNumber, totalWithPenalty, penalty);

            decimal accruedInterest = MoneyConstants.Round(totalAmount - loan.OutstandingPrincipal);

            return Result<ForeclosureQuoteDto>.Success(new ForeclosureQuoteDto
            {
                LoanId = loan.Id,
                OutstandingPrincipal = loan.OutstandingPrincipal,
                AccruedInterest = accruedInterest,
                PrepaymentPenalty = penalty,
                TotalOverdueFees = 0m,
                TotalForeclosureAmount = totalWithPenalty,
                QuoteGeneratedAt = DateTime.UtcNow,
                ValidUntil = DateTime.UtcNow.AddDays(2)
            });
        }
        catch (InvalidOperationException ex)
        {
            return Result<ForeclosureQuoteDto>.Failure(ex.Message);
        }
    }
}
