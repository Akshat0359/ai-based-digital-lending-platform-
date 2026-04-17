using MudBlazor;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Components;

/// <summary>
/// Shared UI mappings for <see cref="KycStatus"/>. Centralised so that multiple
/// admin pages (KYC queue, KYC review, Financial Statements picker, …) render
/// the same colour / icon without taking dependencies on each other's code-behind.
/// </summary>
internal static class KycStatusDisplay
{
    /// <summary>MudBlazor colour associated with a KYC status.</summary>
    public static Color GetColor(KycStatus status) => status switch
    {
        KycStatus.Pending => Color.Default,
        KycStatus.Submitted => Color.Warning,
        KycStatus.Verified => Color.Success,
        KycStatus.Rejected => Color.Error,
        _ => Color.Default
    };

    /// <summary>Material icon associated with a KYC status.</summary>
    public static string GetIcon(KycStatus status) => status switch
    {
        KycStatus.Pending => Icons.Material.Filled.HourglassEmpty,
        KycStatus.Submitted => Icons.Material.Filled.RateReview,
        KycStatus.Verified => Icons.Material.Filled.VerifiedUser,
        KycStatus.Rejected => Icons.Material.Filled.Cancel,
        _ => Icons.Material.Filled.Help
    };

    /// <summary>
    /// Short Indian-rupee formatting for monetary amounts in admin tables.
    /// Converts to Lakhs (L) or Crores (Cr) for large values so chip widths
    /// stay readable.
    /// </summary>
    public static string FormatAmount(decimal amount) => amount switch
    {
        >= 1_00_00_000m => $"₹{amount / 1_00_00_000m:F2} Cr",
        >= 1_00_000m => $"₹{amount / 1_00_000m:F2} L",
        _ => $"₹{amount:N0}"
    };
}
