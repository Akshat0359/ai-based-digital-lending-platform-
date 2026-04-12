using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>Handles loan application creation — validates eligibility and generates ApplicationNumber.</summary>
public class CreateLoanApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<CreateLoanApplicationCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public CreateLoanApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<CreateLoanApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        CreateLoanApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("create loan application");

        // Load borrower
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null)
            return Result<LoanApplicationDetailDto>.Failure("Borrower profile not found. Complete KYC first.");

        if (!borrower.CanApplyForLoan())
            return Result<LoanApplicationDetailDto>.Failure(
                $"KYC must be Verified before applying. Current status: {borrower.KycStatus}.");

        // Load product
        var product = await _unitOfWork.LoanProducts.GetByIdAsync(request.LoanProductId, cancellationToken);
        if (product is null)
            return Result<LoanApplicationDetailDto>.Failure("Loan product not found.");

        if (!product.IsActive)
            return Result<LoanApplicationDetailDto>.Failure("This loan product is no longer available.");

        if (!product.ValidateAmount(request.RequestedAmount))
            return Result<LoanApplicationDetailDto>.Failure(
                $"Loan amount must be between ₹{product.MinAmount:N0} and ₹{product.MaxAmount:N0}.");

        if (!product.ValidateTenure(request.RequestedTenureMonths))
            return Result<LoanApplicationDetailDto>.Failure(
                $"Loan tenure must be between {product.MinTenureMonths} and {product.MaxTenureMonths} months.");

        // Generate ApplicationNumber: VC-{YYYYMMDD}-{seq:D5}
        var seq = await _unitOfWork.LoanApplications
            .GetNextApplicationNumberSequenceAsync(cancellationToken);
        var applicationNumber = $"VC-{DateTime.UtcNow:yyyyMMdd}-{seq:D5}";

        var application = new Domain.Entities.Lending.LoanApplication
        {
            ApplicationNumber = applicationNumber,
            BorrowerId = borrower.Id,
            LoanProductId = request.LoanProductId,
            RequestedAmount = request.RequestedAmount,
            RequestedTenureMonths = request.RequestedTenureMonths,
            Purpose = request.Purpose,
            Status = ApplicationStatus.Draft,
            CurrentStep = 1,
            LoanProduct = product
        };

        var created = await _unitOfWork.LoanApplications.AddAsync(application, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation(
            "Loan application {AppNumber} created for Borrower {BorrowerId}",
            applicationNumber, borrower.Id);

        return Result<LoanApplicationDetailDto>.Success(created.ToDetailDto());
    }
}
