namespace VelocityCredit.Domain.Enums;

/// <summary>Delivery channel for admin alert notifications.</summary>
public enum AdminAlertChannel
{
    /// <summary>In-application notification only.</summary>
    InApp = 0,

    /// <summary>Email notification only.</summary>
    Email = 1,

    /// <summary>Both in-app and email notifications.</summary>
    Both = 2,
}
