using MudBlazor;
using VelocityCredit.Domain.Enums;

namespace VelocityCredit.AdminUi.Components;

/// <summary>
/// Shared UI mappings for notification enums. Centralised so that the
/// notifications admin page (and any future borrower-facing inbox) render the
/// same colour / icon without taking dependencies on each other's code-behind.
/// </summary>
internal static class NotificationDisplay
{
    /// <summary>MudBlazor colour associated with a notification channel.</summary>
    public static Color GetChannelColor(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Email => Color.Info,
        NotificationChannel.Sms => Color.Secondary,
        NotificationChannel.InApp => Color.Primary,
        _ => Color.Default
    };

    /// <summary>Material icon associated with a notification channel.</summary>
    public static string GetChannelIcon(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Email => Icons.Material.Filled.Email,
        NotificationChannel.Sms => Icons.Material.Filled.Sms,
        NotificationChannel.InApp => Icons.Material.Filled.Notifications,
        _ => Icons.Material.Filled.Help
    };

    /// <summary>MudBlazor colour associated with a notification type.</summary>
    public static Color GetTypeColor(NotificationType type) => type switch
    {
        NotificationType.PaymentConfirmation => Color.Success,
        NotificationType.DisbursementConfirmation => Color.Success,
        NotificationType.LoanClosed => Color.Success,
        NotificationType.StatementParsed => Color.Info,
        NotificationType.AutoDebitSetup => Color.Info,
        NotificationType.EmiReminder => Color.Warning,
        NotificationType.OverdueAlert => Color.Error,
        NotificationType.PaymentFailed => Color.Error,
        NotificationType.AutoDebitFailed => Color.Error,
        _ => Color.Default
    };

    /// <summary>Material icon associated with a notification type.</summary>
    public static string GetTypeIcon(NotificationType type) => type switch
    {
        NotificationType.PaymentConfirmation => Icons.Material.Filled.Payments,
        NotificationType.PaymentFailed => Icons.Material.Filled.MoneyOff,
        NotificationType.EmiReminder => Icons.Material.Filled.Schedule,
        NotificationType.OverdueAlert => Icons.Material.Filled.WarningAmber,
        NotificationType.DisbursementConfirmation => Icons.Material.Filled.AccountBalance,
        NotificationType.LoanClosed => Icons.Material.Filled.CheckCircle,
        NotificationType.AutoDebitSetup => Icons.Material.Filled.Autorenew,
        NotificationType.AutoDebitFailed => Icons.Material.Filled.SyncProblem,
        NotificationType.StatementParsed => Icons.Material.Filled.Assessment,
        _ => Icons.Material.Filled.Notifications
    };

    /// <summary>Truncates a notification body for tabular display.</summary>
    public static string Truncate(string? text, int maxLength = 80)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";
    }
}
