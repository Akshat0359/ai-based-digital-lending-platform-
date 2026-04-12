using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Retrieves a loan application by ID with ownership check for non-admin callers.</summary>
public class GetLoanApplicationByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetLoanApplicationByIdQuery, LoanApplicationDetailDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetLoanApplicationByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetLoanApplicationByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<LoanApplicationDetailDto?> Handle(
        GetLoanApplicationByIdQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get loan application");

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return null;

        // Non-admin: ownership check
        if (!request.IsAdmin)
        {
            var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
            if (borrower is null || application.BorrowerId != borrower.Id)
                return null; // Return null (not 403) to avoid information leakage
        }

        return application.ToDetailDto();
    }
}
