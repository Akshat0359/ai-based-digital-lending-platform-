using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Handles admin KYC verification.</summary>
public class VerifyKycCommandHandler
    : BaseCommandHandler, IRequestHandler<VerifyKycCommand, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public VerifyKycCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<VerifyKycCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        VerifyKycCommand request,
        CancellationToken cancellationToken)
    {
        var adminUserId = GetCurrentUserId("verify KYC").ToString();

        var borrower = await _unitOfWork.Borrowers.GetByIdAsync(request.BorrowerId, cancellationToken);
        if (borrower is null)
            return Result<BorrowerProfileDto>.Failure("Borrower not found.");

        try
        {
            borrower.VerifyKyc(adminUserId);
        }
        catch (InvalidOperationException ex)
        {
            return Result<BorrowerProfileDto>.Failure(ex.Message);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("KYC verified for Borrower {BorrowerId} by Admin {AdminId}",
            request.BorrowerId, adminUserId);
        return Result<BorrowerProfileDto>.Success(borrower.ToDto());
    }
}
