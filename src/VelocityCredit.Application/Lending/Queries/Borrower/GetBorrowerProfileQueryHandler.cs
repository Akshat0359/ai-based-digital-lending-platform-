using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>Retrieves the borrower profile for the current user. Returns null if not yet created.</summary>
public class GetBorrowerProfileQueryHandler
    : BaseCommandHandler, IRequestHandler<GetBorrowerProfileQuery, BorrowerProfileDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetBorrowerProfileQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetBorrowerProfileQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<BorrowerProfileDto?> Handle(
        GetBorrowerProfileQuery request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("get borrower profile");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        return borrower?.ToDto();
    }
}
