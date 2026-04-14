namespace VelocityCredit.Domain.Enums;

/// <summary>Type of spending anomaly detected.</summary>
public enum AnomalyAlertType
{
    SpendingAnomaly = 0,      // General spending pattern anomaly
    UnusualAmount = 1,         // Transaction amount significantly different from norm
    UnusualTime = 2,           // Transaction at atypical time (night, etc.)
    FrequencySpike = 3,        // Unusually high transaction frequency
    NewMerchantCategory = 4    // Spending in previously unseen category
}
