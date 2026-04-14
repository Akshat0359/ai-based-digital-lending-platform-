namespace VelocityCredit.Domain.Enums;

/// <summary>Role of a chat message participant.</summary>
public enum ChatRole
{
    User = 0,
    Assistant = 1,
    System = 2    // Internal only — never exposed to API
}
