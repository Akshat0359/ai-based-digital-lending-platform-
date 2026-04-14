namespace VelocityCredit.Domain.Enums;

/// <summary>Credit risk level derived from default probability.</summary>
public enum RiskLevel
{
    Low = 0,       // P(default) < 0.15
    Medium = 1,    // P(default) < 0.35
    High = 2,      // P(default) < 0.60
    VeryHigh = 3   // P(default) ≥ 0.60
}
