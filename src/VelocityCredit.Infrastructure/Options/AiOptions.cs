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

    /// <summary>
    /// Shared OpenAI credentials used by both the chatbot and the GPT-based
    /// transaction categorization service. A single API key enables both
    /// integrations so operators only need to configure one secret.
    /// </summary>
    public OpenAIOptions OpenAI { get; set; } = new();

    /// <summary>
    /// Configuration for the GPT-based transaction categorization service.
    /// See GAP_01 §2A and GAP_04 §2.3 for the full specification.
    /// </summary>
    public TransactionCategorizationOptions TransactionCategorization { get; set; } = new();
}

/// <summary>
/// Shared OpenAI connection configuration. The <see cref="ApiKey"/> is a secret
/// and must NOT be committed to source control. Use .NET User Secrets or the
/// <c>AI__OpenAI__ApiKey</c> environment variable in production.
/// </summary>
public sealed class OpenAIOptions
{
    /// <summary>OpenAI API key used by chatbot and transaction categorization.</summary>
    public string? ApiKey { get; set; }
}

/// <summary>
/// GPT-based transaction categorization service configuration.
/// </summary>
public sealed class TransactionCategorizationOptions
{
    /// <summary>OpenAI model to use for categorization. Defaults to GPT-5.4 Nano.</summary>
    public string ModelId { get; set; } = "gpt-5.4-nano";

    /// <summary>Max tokens for the categorization response.</summary>
    public int MaxTokens { get; set; } = 4096;

    /// <summary>Temperature for categorization (lower = more deterministic).</summary>
    public float Temperature { get; set; } = 0.1f;

    /// <summary>Timeout in seconds for the API call.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Maximum unique descriptions per API call batch.</summary>
    public int MaxDescriptionsPerBatch { get; set; } = 100;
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

    public string ModelId { get; set; } = "gpt-5.4-nano";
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
