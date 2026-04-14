namespace VelocityCredit.Domain.Enums;

/// <summary>Financial health category derived from delinquency probability.</summary>
public enum HealthCategory
{
    Healthy = 0,   // P(delinquent) < 0.10
    AtRisk = 1,    // P(delinquent) < 0.50
    Critical = 2   // P(delinquent) ≥ 0.50
}
