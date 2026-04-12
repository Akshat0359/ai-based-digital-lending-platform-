using MediatR;
using Microsoft.Extensions.Logging;
using VelocityCredit.Application.Abstractions;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Queries.LoanProduct;

/// <summary>Retrieves a single loan product by ID.</summary>
public class GetLoanProductByIdQueryHandler
    : BaseCommandHandler, IRequestHandler<GetLoanProductByIdQuery, LoanProductDto?>
{
    private readonly IUnitOfWork _unitOfWork;

    public GetLoanProductByIdQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILogger<GetLoanProductByIdQueryHandler> logger)
        : base(currentUser, logger)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<LoanProductDto?> Handle(
        GetLoanProductByIdQuery request,
        CancellationToken cancellationToken)
    {
        var product = await _unitOfWork.LoanProducts.GetByIdAsync(request.ProductId, cancellationToken);
        return product?.ToDto();
    }
}
