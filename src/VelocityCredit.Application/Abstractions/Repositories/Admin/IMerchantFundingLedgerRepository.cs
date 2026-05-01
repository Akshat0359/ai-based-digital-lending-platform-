using VelocityCredit.Domain.Entities.Admin;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Application.Abstractions.Repositories.Admin;

/// <summary>
/// Repository for the append-only merchant funding ledger driving WS-8
/// pre-disbursement balance checks and admin reporting. Phase 02 §16.1.
/// </summary>
public interface IMerchantFundingLedgerRepository
{
    /// <summary>Appends a new ledger row.</summary>
    Task<MerchantFundingLedger> AddAsync(MerchantFundingLedger row, CancellationToken ct = default);

    /// <summary>Looks up a ledger row by primary key (admin detail screens).</summary>
    Task<MerchantFundingLedger?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Looks up a ledger row by <c>(Source, ReferenceId)</c> — used by the
    /// <c>transfer.processed</c> handler to avoid double-posting on webhook
    /// redeliveries.
    /// </summary>
    Task<MerchantFundingLedger?> GetByReferenceAsync(
        string source, string referenceId, CancellationToken ct = default);

    /// <summary>
    /// Returns the most-recent <c>BalanceAfter</c> snapshot known to the ledger,
    /// or null when no snapshot has been written. Used by
    /// <c>BalanceSnapshotJob</c> to seed the time-series chart.
    /// </summary>
    Task<decimal?> GetLatestBalanceAsync(CancellationToken ct = default);

    /// <summary>Paginated time-series for the admin Funding Ledger page.</summary>
    Task<(IReadOnlyList<MerchantFundingLedger> Items, int TotalCount)> ListAsync(
        FundingDirection? direction,
        DateTime? occurredFrom,
        DateTime? occurredTo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Sums <see cref="MerchantFundingLedger.Amount"/> for all rows in the supplied
    /// inclusive date range, optionally filtered by <see cref="FundingDirection"/>.
    /// Used by the admin funding balance KPI strip (Phase 03 §23.5).
    /// </summary>
    Task<decimal> SumAmountAsync(
        FundingDirection? direction,
        DateTime occurredFrom,
        DateTime occurredTo,
        CancellationToken ct = default);
}
