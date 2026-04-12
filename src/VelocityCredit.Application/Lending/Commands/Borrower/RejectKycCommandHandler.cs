using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Handles admin KYC rejection.</summary>
public class RejectKycCommandHandler
    : BaseCommandHandler, IRequestHandler<RejectKycCommand, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public RejectKycCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<RejectKycCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        RejectKycCommand request,
        CancellationToken cancellationToken)
    {
        var adminUserId = GetCurrentUserId("reject KYC").ToString();

        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<BorrowerProfileDto>.Failure("Borrower not found.");

        try
        {
            borrower.RejectKyc(adminUserId, request.RejectionReason);
        }
        catch (InvalidOperationException ex)
        {
            return Result<BorrowerProfileDto>.Failure(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Result<BorrowerProfileDto>.Failure(ex.Message);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("KYC rejected for Borrower {BorrowerId} by Admin {AdminId}",
            request.BorrowerId, adminUserId);
        return Result<BorrowerProfileDto>.Success(borrower.ToDto());
    }
}
