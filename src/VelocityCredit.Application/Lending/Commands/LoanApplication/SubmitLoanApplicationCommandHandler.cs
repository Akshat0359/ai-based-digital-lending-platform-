using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.LoanApplication;

/// <summary>
/// Handles application submission — performs full validation (fields, documents)
/// then transitions Draft → Submitted.
/// </summary>
public class SubmitLoanApplicationCommandHandler
    : BaseCommandHandler, IRequestHandler<SubmitLoanApplicationCommand, Result<LoanApplicationDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;

    public SubmitLoanApplicationCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<SubmitLoanApplicationCommandHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LoanApplicationDetailDto>> Handle(
        SubmitLoanApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId("submit loan application");

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result<LoanApplicationDetailDto>.Failure("Application not found.");

        // Ownership check
        var borrower = await _unitOfWork.Borrowers.GetByUserIdAsync(userId, cancellationToken);
        if (borrower is null || application.BorrowerId != borrower.Id)
            return Result<LoanApplicationDetailDto>.Failure("Access denied.");

        // Full field validation
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(application.PersonalInfoJson))
            errors.Add("Step 1 (Personal Info) is incomplete.");
        if (string.IsNullOrWhiteSpace(application.FinancialInfoJson))
            errors.Add("Step 2 (Financial Info) is incomplete.");

        // Document validation — check required doc types are uploaded
        if (application.LoanProduct is not null)
        {
            var requiredDocs = application.LoanProduct.GetRequiredDocuments();
            var uploadedTypes = application.Documents
                .Where(d => !d.IsDeleted)
                .Select(d => d.DocumentType)
                .ToHashSet();
            var missing = requiredDocs.Where(r => !uploadedTypes.Contains(r)).ToList();
            if (missing.Count > 0)
                errors.Add($"Missing required documents: {string.Join(", ", missing)}.");
        }

        if (errors.Count > 0)
            return Result<LoanApplicationDetailDto>.Failure("Application is incomplete.", errors);

        try
        {
            application.Submit();
        }
        catch (InvalidOperationException ex)
        {
            return Result<LoanApplicationDetailDto>.Failure(ex.Message);
        }

        await _unitOfWork.LoanApplications.UpdateAsync(application, application.RowVersion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        Logger.LogInformation("Application {AppNumber} submitted by Borrower {BorrowerId}",
            application.ApplicationNumber, borrower.Id);

        return Result<LoanApplicationDetailDto>.Success(application.ToDetailDto());
    }
}
