using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Application.Lending.Events;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>Handles borrower profile creation.</summary>
public class CreateBorrowerProfileCommandHandler
    : BaseCommandHandler, IRequestHandler<CreateBorrowerProfileCommand, Result<BorrowerProfileDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;

    public CreateBorrowerProfileCommandHandler(
        IUnitOfWork unitOfWork,
        IPublisher publisher,
        ICurrentUser currentUser,
        ILogger<CreateBorrowerProfileCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
        _publisher = publisher;
    }

    public async Task<Result<BorrowerProfileDto>> Handle(
        CreateBorrowerProfileCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("create borrower profile");

        // Guard: one profile per user
        if (await _unitOfWork.Borrowers.ExistsByUserIdAsync(userId, cancellationToken))
            return Result<BorrowerProfileDto>.Failure("A borrower profile already exists for this account.");

        // Guard: PAN uniqueness
        if (await _unitOfWork.Borrowers.ExistsByPanNumberAsync(request.PanNumber, cancellationToken))
            return Result<BorrowerProfileDto>.Failure("A borrower with this PAN number already exists.");

        // Hash Aadhaar — SHA-256(aadhaar + userId salt). Never store plaintext.
        var aadhaarHash = ComputeAadhaarHash(request.AadhaarNumber, userId);
        var aadhaarLast4 = request.AadhaarNumber.Length >= 4
            ? request.AadhaarNumber[^4..]
            : request.AadhaarNumber;

        var borrower = new Domain.Entities.Lending.Borrower
        {
            UserId = userId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            PanNumber = request.PanNumber.ToUpperInvariant(),
            AadhaarNumberHash = aadhaarHash,
            AadhaarLastFourDigits = aadhaarLast4,
            PhoneNumber = request.PhoneNumber,
            Email = request.Email,
            AddressLine1 = request.AddressLine1,
            AddressLine2 = request.AddressLine2,
            City = request.City,
            State = request.State,
            PinCode = request.PinCode,
            EmploymentType = request.EmploymentType,
            EmployerName = request.EmployerName,
            MonthlyIncome = request.MonthlyIncome,
            ExistingEmiAmount = request.ExistingEmiAmount,
            KycStatus = KycStatus.Pending
        };

        var created = await _unitOfWork.Borrowers.AddAsync(borrower, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Borrower profile created: {BorrowerId} for User: {UserId}", created.Id, userId);

        // Orchestration: notify subscribers that a borrower profile is now
        // available so cross-module side effects (e.g. an automatic bureau /
        // CIBIL pull) can run as soon as PAN is known. Subscribers run
        // best-effort; their failures MUST NOT affect the user-visible
        // profile-creation outcome. We therefore swallow any exception and
        // publish with CancellationToken.None so a client-abort after the
        // borrower was already persisted does not skip orchestration.
        try
        {
            await _publisher.Publish(
                new BorrowerProfileCreatedEvent(
                    BorrowerId: created.Id,
                    UserId: userId,
                    HasPanNumber: !string.IsNullOrWhiteSpace(created.PanNumber)),
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            Logger.LogError(
                ex,
                "Publishing BorrowerProfileCreatedEvent for borrower {BorrowerId} failed; profile creation is unaffected. ExceptionType={ExceptionType}",
                created.Id,
                ex.GetType().FullName);
        }

        return Result<BorrowerProfileDto>.Success(created.ToDto());
    }

    private static string ComputeAadhaarHash(string aadhaar, Guid userIdSalt)
    {
        var input = System.Text.Encoding.UTF8.GetBytes(aadhaar + userIdSalt.ToString("N"));
        var hashBytes = System.Security.Cryptography.SHA256.HashData(input);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
