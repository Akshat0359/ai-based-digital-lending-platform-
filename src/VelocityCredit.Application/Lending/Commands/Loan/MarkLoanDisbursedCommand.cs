using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Loan;

/// <summary>Admin: marks a PendingDisbursement loan as disbursed. Updates EMI due dates from actual disbursement date.</summary>
public record MarkLoanDisbursedCommand(
    Guid LoanId,
    string? DisbursementTransactionId,
    DateTime DisbursedAt
) : IRequest<Result<LoanDetailDto>>;
