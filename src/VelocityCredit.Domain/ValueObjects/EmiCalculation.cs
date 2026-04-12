using VelocityCredit.Domain.Common;

namespace VelocityCredit.Domain.ValueObjects;

/// <summary>
/// Encapsulates the result of an EMI calculation using the reducing-balance method.
/// All amounts are in INR, rounded to 2 decimal places with MidpointRounding.AwayFromZero.
/// </summary>
/// <remarks>
/// Formula: EMI = P × r × (1+r)^n / ((1+r)^n - 1)
/// where r = AnnualRate / 12 / 100 and n = TenureMonths
/// </remarks>
public record EmiCalculation
{
    public decimal EmiAmount { get; init; }
    public decimal TotalInterest { get; init; }
    public decimal TotalPayable { get; init; }
    public int TenureMonths { get; init; }
    public decimal PrincipalAmount { get; init; }
    public decimal InterestRatePerAnnum { get; init; }

    /// <summary>
    /// Calculates EMI and totals from the given inputs.
    /// Uses decimal arithmetic throughout — never float/double.
    /// </summary>
    /// <param name="principal">Loan principal amount (INR).</param>
    /// <param name="annualRatePercent">Annual interest rate as a percentage (e.g., 12.0 for 12%).</param>
    /// <param name="tenureMonths">Loan tenure in months (≥ 1).</param>
    /// <returns>A fully calculated <see cref="EmiCalculation"/> record.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any input is invalid.</exception>
    public static EmiCalculation Calculate(decimal principal, decimal annualRatePercent, int tenureMonths)
    {
        if (principal <= 0) throw new ArgumentOutOfRangeException(nameof(principal), "Principal must be positive.");
        if (annualRatePercent < 0) throw new ArgumentOutOfRangeException(nameof(annualRatePercent), "Interest rate cannot be negative.");
        if (tenureMonths < 1) throw new ArgumentOutOfRangeException(nameof(tenureMonths), "Tenure must be at least 1 month.");

        decimal emi;

        if (annualRatePercent == 0)
        {
            // Zero-interest loan: divide principal equally
            emi = MoneyConstants.Round(principal / tenureMonths);
        }
        else
        {
            // r = monthly rate as a decimal
            decimal r = annualRatePercent / 12m / 100m;
            // (1+r)^n using decimal power via loop to avoid float precision loss
            decimal onePlusRPowN = DecimalPow(1m + r, tenureMonths);
            emi = MoneyConstants.Round(principal * r * onePlusRPowN / (onePlusRPowN - 1m));
        }

        decimal totalPayable = MoneyConstants.Round(emi * tenureMonths);
        decimal totalInterest = MoneyConstants.Round(totalPayable - principal);

        return new EmiCalculation
        {
            PrincipalAmount = principal,
            InterestRatePerAnnum = annualRatePercent,
            TenureMonths = tenureMonths,
            EmiAmount = emi,
            TotalInterest = totalInterest,
            TotalPayable = totalPayable,
        };
    }

    /// <summary>Computes base^exponent using decimal arithmetic to avoid float drift.</summary>
    private static decimal DecimalPow(decimal baseValue, int exponent)
    {
        decimal result = 1m;
        for (int i = 0; i < exponent; i++)
            result *= baseValue;
        return result;
    }
}
