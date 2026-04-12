using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Loan;

/// <summary>Retrieves the EMI repayment schedule for a loan with ownership check.</summary>
public class GetRepaymentScheduleQueryHandler
    : BaseCommandHandler, IRequestHandler<GetRepaymentScheduleQuery, List<EmiDto>?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetRepaymentScheduleQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetRepaymentScheduleQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<List<EmiDto>?> Handle(
        GetRepaymentScheduleQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get repayment schedule");

        var loan = await _unitOfWork.Loans.GetByIdWithDetailsAsync(request.LoanId, cancellationToken);
        if (loan is null)
            return null;

        if (!request.IsAdmin)
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null || loan.BorrowerId != borrower.Id)
                return null;
        }

        return [.. loan.Emis.OrderBy(e => e.InstallmentNumber).Select(e => e.ToDto())];
    }
}
