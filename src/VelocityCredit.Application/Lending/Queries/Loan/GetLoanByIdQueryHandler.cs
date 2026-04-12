using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Retrieves a loan by ID with ownership check for non-admin callers.</summary>
public class GetLoanByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetLoanByIdQuery, LoanDetailDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetLoanByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetLoanByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<LoanDetailDto?> Handle(
        GetLoanByIdQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get loan by id");

        var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return null;

        if (!request.IsAdmin)
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null || loan.BorrowerId != borrower.Id)
                return null;
        }

        return loan.ToDetailDto();
    }
}
