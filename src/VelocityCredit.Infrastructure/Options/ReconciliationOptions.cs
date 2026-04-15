namespace VelocityCredit.Infrastructure.Options;

/// <summary>Configuration options for the reconciliation engine.</summary>
public class ReconciliationOptions
{
    public const string SectionName = "Reconciliation";

    /// <summary>Amount tolerance for matching (default ₹1.00).</summary>
    public decimal AmountToleranceInRupees { get; set; } = 1.00m;

    /// <summary>Maximum reconciliation period in days.</summary>
    public int MaxPeriodDays { get; set; } = 90;

    /// <summary>Scheduled time in IST (HH:mm format).</summary>
    public string ScheduledTimeIst { get; set; } = "02:00";
}
