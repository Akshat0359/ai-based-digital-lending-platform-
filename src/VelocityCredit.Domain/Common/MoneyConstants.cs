namespace VelocityCredit.Domain.Common;

/// <summary>
/// Constants for monetary calculations throughout the lending domain.
/// All amounts are in Indian Rupees (INR). Money value objects are intentionally
/// avoided to keep EF Core configuration simple and consistent with existing Product.Price.
/// </summary>
public static class MoneyConstants
{
    public const string DefaultCurrency = "INR";
    public const int DecimalPlaces = 2;
    public const MidpointRounding RoundingMode = MidpointRounding.AwayFromZero;

    /// <summary>Rounds a decimal value to 2 places using banker's rounding (AwayFromZero).</summary>
    public static decimal Round(decimal value) =>
        Math.Round(value, DecimalPlaces, RoundingMode);
}
