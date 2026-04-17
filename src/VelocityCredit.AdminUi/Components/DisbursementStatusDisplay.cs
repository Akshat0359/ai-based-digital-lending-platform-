using MudBlazor;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Components;

/// <summary>
/// Shared UI mappings for <see cref="DisbursementStatus"/>. Centralised so that
/// admin pages (Disbursements, Loans, …) render the same colour / icon without
/// taking dependencies on each other's code-behind.
/// </summary>
internal static class DisbursementStatusDisplay
{
    /// <summary>MudBlazor colour associated with a disbursement status.</summary>
    public static Color GetColor(DisbursementStatus status) => status switch
    {
        DisbursementStatus.Initiated => Color.Info,
        DisbursementStatus.Processing => Color.Warning,
        DisbursementStatus.Completed => Color.Success,
        DisbursementStatus.Failed => Color.Error,
        DisbursementStatus.Reversed => Color.Dark,
        _ => Color.Default
    };

    /// <summary>Material icon associated with a disbursement status.</summary>
    public static string GetIcon(DisbursementStatus status) => status switch
    {
        DisbursementStatus.Initiated => Icons.Material.Filled.PlayCircleOutline,
        DisbursementStatus.Processing => Icons.Material.Filled.HourglassTop,
        DisbursementStatus.Completed => Icons.Material.Filled.CheckCircle,
        DisbursementStatus.Failed => Icons.Material.Filled.ErrorOutline,
        DisbursementStatus.Reversed => Icons.Material.Filled.Undo,
        _ => Icons.Material.Filled.Help
    };

    /// <summary>True when the disbursement is eligible for a retry action.</summary>
    public static bool CanRetry(DisbursementStatus status) => status == DisbursementStatus.Failed;
}
