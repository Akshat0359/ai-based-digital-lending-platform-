namespace VelocityCredit.Infrastructure.Options;

/// <summary>
/// Root configuration for all AI services.
/// Bound from appsettings.json section "AI".
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "AI";

    /// <summary>Relative directory containing ONNX model files.</summary>
    public string ModelsPath { get; set; } = "AI/Models";

    public CreditScoringOptions CreditScoring { get; set; } = new();
    public FinancialHealthOptions FinancialHealth { get; set; } = new();
    public AnomalyDetectionOptions AnomalyDetection { get; set; } = new();
    public LoanRecommendationOptions LoanRecommendation { get; set; } = new();
    public ChatbotOptions Chatbot { get; set; } = new();
}

/// <summary>Credit scoring model configuration.</summary>
public sealed class CreditScoringOptions
{
    /// <summary>ONNX model file name relative to ModelsPath.</summary>
    public string ModelFileName { get; set; } = "credit_scoring_v1.onnx";

    public RiskThresholdOptions RiskThresholds { get; set; } = new();
}

/// <summary>Probability thresholds for risk category mapping.</summary>
public sealed class RiskThresholdOptions
{
    /// <summary>P(default) below this → Low risk.</summary>
    public float Low { get; set; } = 0.15f;

    /// <summary>P(default) below this → Medium risk.</summary>
    public float Medium { get; set; } = 0.35f;

    /// <summary>P(default) below this → High risk.</summary>
    public float High { get; set; } = 0.60f;
}

/// <summary>Financial health model configuration.</summary>
public sealed class FinancialHealthOptions
{
    public string ModelFileName { get; set; } = "financial_health_v3_rf_processed_input.onnx";

    /// <summary>P(delinquent) below this → Healthy.</summary>
    public float HealthyThreshold { get; set; } = 0.10f;

    /// <summary>P(delinquent) below this → AtRisk; above → Critical.</summary>
    public float AtRiskThreshold { get; set; } = 0.50f;
}

/// <summary>Anomaly detection model configuration.</summary>
public sealed class AnomalyDetectionOptions
{
    public string ModelFileName { get; set; } = "anomaly_detection_v1.onnx";

    /// <summary>P(fraud) threshold above which a transaction is flagged.</summary>
    public float AnomalyProbabilityThreshold { get; set; } = 0.50f;

    /// <summary>Maximum stored alerts per borrower.</summary>
    public int MaxAlertsPerBorrower { get; set; } = 100;
}

/// <summary>Loan recommendation model configuration.</summary>
public sealed class LoanRecommendationOptions
{
    public string ModelFileName { get; set; } = "loan_recommendation_v1.onnx";

    /// <summary>Hours before a recommendation expires.</summary>
    public int RecommendationExpiryHours { get; set; } = 24;

    /// <summary>Minimum probability to include in results.</summary>
    public float MinProbabilityThreshold { get; set; } = 0.05f;
}

/// <summary>AI chatbot configuration.</summary>
public sealed class ChatbotOptions
{
    /// <summary>"OpenAI" or "Ollama".</summary>
    public string Provider { get; set; } = "OpenAI";

    public string ModelId { get; set; } = "gpt-4o-mini";
    public string? ApiKey { get; set; }
    public int MaxTokens { get; set; } = 1024;
    public float Temperature { get; set; } = 0.3f;
    public int MaxMessagesPerConversation { get; set; } = 100;
    public int MaxConversationsPerUser { get; set; } = 50;

    /// <summary>Ollama endpoint for local development.</summary>
    public string? OllamaEndpoint { get; set; }

    /// <summary>Ollama model name for local development.</summary>
    public string? OllamaModel { get; set; }
}
