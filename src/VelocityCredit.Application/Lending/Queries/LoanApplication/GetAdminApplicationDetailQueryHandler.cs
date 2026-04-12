using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanApplication;

/// <summary>Retrieves the admin-facing full detail of a loan application, including borrower profile and DTI.</summary>
public class GetAdminApplicationDetailQueryHandler
    : BaseCommandHandler, IRequestHandler<GetAdminApplicationDetailQuery, AdminApplicationDetailDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetAdminApplicationDetailQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetAdminApplicationDetailQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<AdminApplicationDetailDto?> Handle(
        GetAdminApplicationDetailQuery request,
        CancellationToken cancellationToken)
    {
        GetCurrentUserId("get admin application detail"); // Ensures admin is authenticated

        var application = await _unitOfWork.LoanApplications
            .GetByIdWithDetailsAsync(request.ApplicationId, cancellationToken);

        return application?.ToAdminDetailDto();
    }
}
