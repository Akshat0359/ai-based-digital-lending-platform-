using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;
using VelocityCredit.Domain.Entities.Lending;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Lending.Commands.Guarantor;

/// <summary>Handles adding a guarantor to a Draft application. Enforces ownership and 2-guarantor limit.</summary>
public class AddGuarantorCommandHandler
    : BaseCommandHandler, IRequestHandler<AddGuarantorCommand, Result<GuarantorDto>>
{
    private const int MaxGuarantors = 2;
    private readonly IUnitOfWork _unitOfWork;

    public AddGuarantorCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<AddGuarantorCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<GuarantorDto>> Handle(
        AddGuarantorCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("add guarantor");

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<GuarantorDto>.Failure("Application not found.");

        // Ownership check
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || application.BorrowerId != borrower.Id)
            return Result<GuarantorDto>.Failure("Access denied.");

        // Only Draft applications can have guarantors added
        if (application.Status != ApplicationStatus.Draft)
            return Result<GuarantorDto>.Failure(
                "Guarantors can only be added to a Draft application.");

        // Enforce limit
        var existing = await _unitOfWork.Guarantors
            .GetByApplicationIdAsync(request.ApplicationId, cancellationToken);
        if (existing.Count() >= MaxGuarantors)
            return Result<GuarantorDto>.Failure(
                $"Maximum of {MaxGuarantors} guarantors allowed per application.");

        var guarantor = new Domain.Entities.Lending.Guarantor
        {
            LoanApplicationId = request.ApplicationId,
            Name = request.Name,
            Relationship = request.Relationship,
            PhoneNumber = request.PhoneNumber,
            Email = request.Email,
            PanNumber = request.PanNumber,
            EmploymentType = request.EmploymentType,
            MonthlyIncome = request.MonthlyIncome,
            DocumentId = request.DocumentId,
        };

        var created = await _unitOfWork.Guarantors.AddAsync(guarantor, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Guarantor {Name} added to Application {AppId}", request.Name, request.ApplicationId);

        return Result<GuarantorDto>.Success(created.ToDto());
    }
}
