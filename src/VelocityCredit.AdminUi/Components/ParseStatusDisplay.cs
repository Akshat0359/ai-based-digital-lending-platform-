using MudBlazor;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Components;

/// <summary>
/// Shared UI mappings for <see cref="ParseStatus"/>. Centralised so admin pages
/// that surface bank-statement parsing state (Financial Statements picker,
/// log analysis, …) render consistent colours and icons.
/// </summary>
internal static class ParseStatusDisplay
{
    /// <summary>MudBlazor colour associated with a parse status.</summary>
    public static Color GetColor(ParseStatus status) => status switch
    {
        ParseStatus.Pending => Color.Default,
        ParseStatus.Parsing => Color.Info,
        ParseStatus.Parsed => Color.Success,
        ParseStatus.PartiallyParsed => Color.Warning,
        ParseStatus.Failed => Color.Error,
        _ => Color.Default
    };

    /// <summary>Material icon associated with a parse status.</summary>
    public static string GetIcon(ParseStatus status) => status switch
    {
        ParseStatus.Pending => Icons.Material.Filled.HourglassEmpty,
        ParseStatus.Parsing => Icons.Material.Filled.Sync,
        ParseStatus.Parsed => Icons.Material.Filled.CheckCircle,
        ParseStatus.PartiallyParsed => Icons.Material.Filled.WarningAmber,
        ParseStatus.Failed => Icons.Material.Filled.Error,
        _ => Icons.Material.Filled.Help
    };

    /// <summary>
    /// Returns <c>true</c> when the log has (at least some) parsed records and
    /// therefore an associated financial statement that can be opened.
    /// </summary>
    public static bool HasStatement(ParseStatus status) =>
        status is ParseStatus.Parsed or ParseStatus.PartiallyParsed;
}
