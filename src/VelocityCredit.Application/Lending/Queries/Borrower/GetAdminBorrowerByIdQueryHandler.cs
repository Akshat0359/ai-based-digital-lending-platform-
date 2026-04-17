using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.Borrower;

/// <summary>
/// Handles <see cref="GetAdminBorrowerByIdQuery"/>.
/// </summary>
public class GetAdminBorrowerByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAdminBorrowerByIdQuery, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAdminBorrowerByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAdminBorrowerByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        GetAdminBorrowerByIdQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get borrower by id (admin)"); // ensure admin is authenticated

        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<BorrowerProfileDto>.Failure("Borrower not found");

        return Result<BorrowerProfileDto>.Success(borrower.ToDto());
    }
}
