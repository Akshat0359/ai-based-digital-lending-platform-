using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Payments;

namespace VelocityCredit.Application.Admin.Queries.Disbursements;

/// <summary>
/// Retrieves a single disbursement transfer by its identifier.
/// </summary>
public sealed record GetDisbursementByIdQuery(Guid DisbursementTransferId)
    : IRequest<Result<DisbursementTransferDto>>;
