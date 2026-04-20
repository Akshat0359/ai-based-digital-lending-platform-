using MediatR;
using VelocityCredit.Application.Common;
using VelocityCredit.Contracts.Lending;

namespace VelocityCredit.Application.Lending.Commands.Borrower;

/// <summary>
/// Triggers a bureau score fetch for the specified borrower and persists
/// the result (score + provenance) on the <c>Borrower</c> aggregate, along
/// with an append-only audit row in <c>BureauCheckHistory</c>.
/// </summary>
/// <param name="BorrowerId">Target borrower. Must be the caller's own borrower unless <see cref="AllowAnyBorrower"/> is true.</param>
/// <param name="Force">
/// Bypass the cached-score short-circuit and always call the provider.
/// Restricted to admin callers (see <see cref="AllowAnyBorrower"/>).
/// </param>
/// <param name="AllowAnyBorrower">
/// Set by admin endpoints to bypass the "caller owns borrower" ownership check.
/// Borrower endpoints MUST leave this false.
/// </param>
public sealed record RunBureauCheckCommand(
    Guid BorrowerId,
    bool Force = false,
    bool AllowAnyBorrower = false) : IRequest<Result<BureauCheckResultDto>>;
