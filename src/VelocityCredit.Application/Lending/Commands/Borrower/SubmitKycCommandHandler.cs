using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Handles KYC submission — validates completeness then calls Borrower.SubmitKyc().</summary>
public class SubmitKycCommandHandler
    : BaseCommandHandler, IRequestHandler<SubmitKycCommand, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public SubmitKycCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<SubmitKycCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        SubmitKycCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("submit KYC");

        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return Result<BorrowerProfileDto>.Failure("Borrower profile not found. Please complete your profile first.");

        // Completeness checks before calling domain method
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(borrower.PanNumber)) missing.Add("PAN number");
        if (string.IsNullOrWhiteSpace(borrower.AadhaarLastFourDigits)) missing.Add("Aadhaar details");
        if (string.IsNullOrWhiteSpace(borrower.AddressLine1)) missing.Add("Address");
        if (string.IsNullOrWhiteSpace(borrower.PhoneNumber)) missing.Add("Phone number");
        if (missing.Count > 0)
            return Result<BorrowerProfileDto>.Failure(
                "Profile is incomplete.", missing.Select(f => $"Missing: {f}"));

        try
        {
            borrower.SubmitKyc();
        }
        catch (InvalidOperationException ex)
        {
            return Result<BorrowerProfileDto>.Failure(ex.Message);
        }

        // GetByUserIdAsync returns the borrower with AsNoTracking(), so the
        // mutations from SubmitKyc() above are NOT being tracked by EF and
        // would silently be lost on SaveChanges. Re-attach via UpdateAsync
        // (using the loaded RowVersion for optimistic concurrency) so the
        // KycStatus / KycSubmittedAt transitions are actually persisted.
        await _unitOfWork.Borrowers.UpdateAsync(borrower, borrower.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("KYC submitted for Borrower {BorrowerId}", borrower.Id);
        return Result<BorrowerProfileDto>.Success(borrower.ToDto());
    }
}
