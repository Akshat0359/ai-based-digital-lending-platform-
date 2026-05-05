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

    public OpenAiOptions OpenAI { get; set; } = new();
    public CreditScoringOptions CreditScoring { get; set; } = new();
    public FinancialHealthOptions FinancialHealth { get; set; } = new();
    public AnomalyDetectionOptions AnomalyDetection { get; set; } = new();
    public LoanRecommendationOptions LoanRecommendation { get; set; } = new();
    public ChatbotOptions Chatbot { get; set; } = new();
    public TransactionCategorizationOptions TransactionCategorization { get; set; } = new();
}

/// <summary>
/// Shared OpenAI credentials used by all OpenAI-backed services.
/// The <see cref="ApiKey"/> is a secret and must NOT be committed to source control.
/// Use .NET User Secrets (dev) or the <c>AI__OpenAI__ApiKey</c> environment variable (prod).
/// </summary>
public sealed class OpenAiOptions
{
    /// <summary>OpenAI API key used by chatbot and transaction categorization.</summary>
    public string? ApiKey { get; set; }
}

/// <summary>Credit scoring model configuration.</summary>
public sealed class CreditScoringOptions
{
    /// <summary>ONNX model file name relative to ModelsPath.</summary>
    public string ModelFileName { get; set; } = "credit_scoring_v1.onnx";

    public RiskThresholdOptions RiskThresholds { get; set; } = new();

    /// <summary>
    /// Weight (0.0–1.0) given to the CIBIL-implied prior when blending with
    /// the LightGBM model's default probability in
    /// <c>GetCreditScoreQueryHandler</c>. The blended probability is
    /// <c>(1 − w) · model_p + w · clamp((900 − cibil) / 600, 0, 1)</c>.
    /// </summary>
    /// <remarks>
    /// CIBIL is intentionally excluded from the model's training features
    /// to prevent data leakage (see Phase 4.1 training notebook). The
    /// customer-facing Velocity Score is supposed to combine the model
    /// output and CIBIL externally; this knob controls that combination.
    /// 0.0 = pure model, 1.0 = pure CIBIL, 0.5 = balanced (default).
    /// </remarks>
    public decimal CibilBlendWeight { get; set; } = 0.5m;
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

/// <summary>
/// Configuration for the GPT-based transaction categorization service.
/// Bound from appsettings.json section "AI:TransactionCategorization".
/// </summary>
public sealed class TransactionCategorizationOptions
{
    /// <summary>OpenAI model identifier to use for categorization.</summary>
    public string ModelId { get; set; } = "gpt-5.4-nano";

    /// <summary>Maximum tokens in the GPT response.</summary>
    public int MaxTokens { get; set; } = 4096;

    /// <summary>
    /// Temperature for categorization. Low value (0.1) for deterministic output.
    /// </summary>
    public float Temperature { get; set; } = 0.1f;

    /// <summary>HTTP timeout for the GPT call in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Maximum unique (Description, IsCredit) pairs sent per GPT batch.
    /// Reduces API cost by deduplicating identical descriptions.
    /// </summary>
    public int MaxDescriptionsPerBatch { get; set; } = 100;
}
