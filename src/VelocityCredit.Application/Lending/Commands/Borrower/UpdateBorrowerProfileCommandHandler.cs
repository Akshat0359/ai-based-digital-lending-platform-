using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Handles borrower profile updates with optimistic concurrency.</summary>
public class UpdateBorrowerProfileCommandHandler
    : BaseCommandHandler, IRequestHandler<UpdateBorrowerProfileCommand, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateBorrowerProfileCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<UpdateBorrowerProfileCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        UpdateBorrowerProfileCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("update borrower profile");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return Result<BorrowerProfileDto>.Failure("Borrower profile not found.");

        // If KYC-sensitive fields change, reset KYC to Pending so re-verification is required.
        bool kycSensitiveChanged =
            borrower.DateOfBirth != request.DateOfBirth ||
            borrower.EmploymentType != request.EmploymentType ||
            borrower.MonthlyIncome != request.MonthlyIncome;

        borrower.FirstName = request.FirstName;
        borrower.LastName = request.LastName;
        borrower.DateOfBirth = request.DateOfBirth;
        borrower.Gender = request.Gender;
        borrower.PhoneNumber = request.PhoneNumber;
        borrower.Email = request.Email;
        borrower.AddressLine1 = request.AddressLine1;
        borrower.AddressLine2 = request.AddressLine2;
        borrower.City = request.City;
        borrower.State = request.State;
        borrower.PinCode = request.PinCode;
        borrower.EmploymentType = request.EmploymentType;
        borrower.EmployerName = request.EmployerName;
        borrower.MonthlyIncome = request.MonthlyIncome;
        borrower.ExistingEmiAmount = request.ExistingEmiAmount;

        if (kycSensitiveChanged && borrower.KycStatus == KycStatus.Verified)
        {
            borrower.KycStatus = KycStatus.Pending;
            borrower.KycVerifiedAt = null;
            borrower.KycVerifiedBy = null;
            Logger.LogWarning(
                "KYC reset to Pending for Borrower {BorrowerId} — KYC-sensitive fields changed", borrower.Id);
        }

        await _unitOfWork.Borrowers.UpdateAsync(borrower, request.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Borrower profile updated: {BorrowerId}", borrower.Id);
        return Result<BorrowerProfileDto>.Success(borrower.ToDto());
    }
}
