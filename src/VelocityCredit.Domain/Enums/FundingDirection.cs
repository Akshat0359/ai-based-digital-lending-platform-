namespace VelocityCredit.Domain.Enums;

/// <summary>
/// Direction of a row in the <see cref="VelocityCredit.Domain.Entities.Admin.MerchantFundingLedger"/>.
/// Models the two-sided ledger between Velocity Credit's nodal account and Razorpay,
/// plus a manual-adjustment escape hatch.
/// </summary>
/// <remarks>
/// Defined in <c>01-OVERVIEW_AND_DOMAIN.md</c> §3.4 / §5.
/// </remarks>
public enum FundingDirection
{
    /// <summary>Velocity bank → Razorpay merchant balance (e.g. NEFT pre-funding).</summary>
    TopUp = 0,

    /// <summary>Razorpay merchant balance → borrower bank account (the disbursement leg).</summary>
    Disbursement = 1,

    /// <summary>Manual correction by an admin (signed adjustment).</summary>
    Adjustment = 2,
}
