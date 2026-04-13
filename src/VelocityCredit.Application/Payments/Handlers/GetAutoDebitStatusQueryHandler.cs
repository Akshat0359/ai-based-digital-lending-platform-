using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Payments.Queries;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Payments.Handlers;

/// <summary>Returns the active auto-debit mandate for a loan.</summary>
public class GetAutoDebitStatusQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAutoDebitStatusQuery, Result<AutoDebitMandateDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAutoDebitStatusQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAutoDebitStatusQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AutoDebitMandateDto>> Handle(
        GetAutoDebitStatusQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get auto-debit status");

        var mandate = await _unitOfWork.AutoDebitMandates.GetByLoanIdAsync(request.LoanId, cancellationToken);
        if (mandate is null)
            return Result<AutoDebitMandateDto>.Failure("Auto-debit mandate not found for this loan");

        return Result<AutoDebitMandateDto>.Success(mandate.ToDto());
    }
}
