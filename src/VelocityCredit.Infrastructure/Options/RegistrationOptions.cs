namespace VelocityCredit.Infrastructure.Options;

public class RegistrationOptions
{
    public const string SectionName = "Registration";

    /// <summary>
    /// When true, new users must confirm their email before they can log in.
    /// When false, EmailConfirmed is set to true on registration and no confirmation token is generated.
    /// Toggle this in appsettings.json under "Registration:RequireEmailConfirmation".
    /// </summary>
    public bool RequireEmailConfirmation { get; set; } = false;
}
