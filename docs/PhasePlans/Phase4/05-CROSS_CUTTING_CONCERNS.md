# Phase 4: Cross-Cutting Concerns

> **Part 5 of 5** — Covers Security, Testing Strategy, Performance & Optimization, Observability, Corner Cases & Edge Conditions, Implementation Order & Dependencies, Recommendations, and Glossary.
>
> **Prerequisite:** Read Parts 1–4 first.

---

## Table of Contents

22. [Security](#22-security)
23. [Testing Strategy](#23-testing-strategy)
24. [Performance & Optimization](#24-performance--optimization)
25. [Observability & Monitoring](#25-observability--monitoring)
26. [Corner Cases & Edge Conditions](#26-corner-cases--edge-conditions)
27. [Implementation Order & Dependencies](#27-implementation-order--dependencies)
28. [Recommendations](#28-recommendations)
29. [Glossary](#29-glossary)

---

## 22. Security

### 22.1 Data Privacy & PII Protection

| Concern | Mitigation |
|---|---|
| **Aadhaar numbers** must never be sent to LLM | Regex filter (`\b[2-9]\d{3}[\s-]?\d{4}[\s-]?\d{4}\b`) strips Aadhaar patterns from chat messages BEFORE sending to OpenAI. Supports space-separated (e.g., "2345 6789 0123") and hyphen-separated (e.g., "2345-6789-0123") formatting. Matches are replaced with `[REDACTED_AADHAAR]` for user transparency. Word boundaries reduce false positives on unrelated 12-digit sequences |
| **PAN numbers** must not be in chat history | Regex filter (`\b[A-Z]{3}[PCHABGJLFT][A-Z]\d{4}[A-Z]\b`) strips PAN patterns. Matches are replaced with `[REDACTED_PAN]` |
| **CIBIL score** is sensitive PII | Show `VelocityScore` (0–1000) to borrowers, never raw P(default) or CIBIL score via the AI endpoints |
| **Chat messages** may contain PII | Store encrypted at rest (SQL Server Transparent Data Encryption). Do NOT log message content — only log metadata (conversationId, timestamp, toolsUsed) |
| **SHAP values** expose model internals | Store raw SHAP in `FeatureImportance` column (JSON). Expose to ADMIN only. Convert to human-readable risk factors for borrowers |
| **LLM API keys** | Store in User Secrets (dev) or Azure Key Vault (prod). NEVER in `appsettings.json` committed to source control. Access via `IConfiguration["OpenAI:ApiKey"]` |
| **ONNX models** contain trained weights | Models are read-only files, not directly exploitable. However, don't serve them as static files — keep in `AI/Models/` outside `wwwroot/` |

### 22.2 Input Validation

| Input | Validation Rule | Why |
|---|---|---|
| Chat messages | Max 4000 chars, HTML-encoded, PII-stripped | Prevent prompt injection, XSS, and data leakage |
| Feature values (ONNX input) | Type-checked `float[]`; sanitize non-finite values before inference: `NaN` → feature's training median (from `model_registry.json`), `+Inf` → feature's training max, `-Inf` → feature's training min. Log warning with feature name and original value when sanitization occurs. Request is still treated as successful. | NaN/Inf inputs can cause ONNX to produce NaN outputs silently; using training medians (rather than 0, which has semantic meaning for financial features) preserves model behavior while making sanitization explicit and auditable |
| BorrowerId in AI requests | Must match authenticated user's borrower profile | Prevent IDOR (one borrower accessing another's credit score) |
| Admin override reason | Min 20 chars, HTML-encoded | Ensure audit trail has meaningful justification |
| Dismissal reason | Min 10 chars, HTML-encoded | Ensure anomaly dismissals are documented |

### 22.3 Prompt Injection Protection

The chatbot uses Semantic Kernel's function calling, which is inherently more resistant to prompt injection than raw completion. Additional safeguards:

1. **System prompt is immutable** — injected in code, not from user input
2. **User messages are clearly role-separated** — Semantic Kernel maintains `AuthorRole.User` vs `AuthorRole.System`
3. **Tool outputs are sanitized** — MediatR query results are JSON-serialized with strict types, not raw strings
4. **No arbitrary code execution** — plugins call predefined MediatR queries, not user-specified commands
5. **Content filtering** — If OpenAI's built-in content filter flags a response, return fallback message

### 22.4 Model Security

| Risk | Mitigation |
|---|---|
| **Model poisoning** (tampered ONNX file) | Compute SHA-256 hash of ONNX files at startup and verify against expected `sha256` values stored per model in `model_registry.json` |
| **Adversarial inputs** | Feature clipping and bounds checking prevent extreme inputs from exploiting model behavior |
| **Model inversion** (inferring training data) | ONNX models output only probabilities, not training examples. SHAP values show feature contributions, not raw data |
| **Feature manipulation** | Feature values are computed server-side from authenticated data sources (Borrower entity), not from client input |

---

## 23. Testing Strategy

### 23.1 Unit Tests

#### AI Service Tests

**File:** `tests/VelocityCredit.UnitTests/Infrastructure/AI/`

**OnnxCreditScoringServiceTests:**
```
- Predict_ValidFeatures_ReturnsDefaultProbability
  → Mock InferenceSession (or use test ONNX model with known outputs)
  → Assert DefaultProbability in [0, 1]

- Predict_AllZeroFeatures_ReturnsValidResult
  → Edge case: all features = 0 should not throw

- Predict_HighRiskFeatures_ReturnsHighRiskLevel
  → Known high-risk input → assert RiskLevel = High/VeryHigh

- Predict_NaNFeature_SanitizesAndLogsWarning
  → NaN in input is replaced with 0 before ONNX inference, warning logged
```

**OnnxAnomalyDetectionServiceTests:**
```
- Detect_NormalTransaction_ReturnsLowScore
- Detect_HighAmountNighttime_ReturnsMaybeAnomaly
- Detect_EmptyTransactionList_ReturnsEmpty
```

**OnnxFinancialHealthServiceTests:**
```
- Classify_HealthyProfile_ReturnsHealthy
- Classify_CriticalProfile_ReturnsCritical
- Classify_MissingIncome_UsesDefaultImputation
```

**SemanticKernelChatbotServiceTests:**
```
- Chat_LoanProductQuestion_ReturnsProductInfo
  → Mock IMediator, verify LoanProductPlugin invoked

- Chat_EmiCalculation_ReturnsAccurateResult
  → Pure math test: ₹5,00,000 at 12% for 24 months → EMI ≈ ₹23,537

- Chat_AadhaarQuestion_DoesNotAskForNumber
  → System prompt test: response must NOT contain Aadhaar digit pattern

- Chat_ApiUnavailable_ReturnsFallbackMessage
  → Mock HttpClient throws → assert friendly fallback
```

#### Feature Mapper Tests

```
- CreditScoringFeatureMapper_BuildsCorrectDimensionVector (14 features)
- CreditScoringFeatureMapper_HandlesZeroIncome_SetsLogToZero
- CreditScoringFeatureMapper_HandlesNullCibilScore_Throws
- AnomalyDetectionFeatureMapper_BuildsCorrectDimensionVector (16 features)
- AnomalyDetectionFeatureMapper_FillsMissingFeaturesWithDefaults
- FinancialHealthFeatureMapper_ClipsOutliers
- FinancialHealthFeatureMapper_ComputesDerivedFeatures
- FinancialHealthFeatureMapper_FeatureOrderMatchesNotebook
```

#### CQRS Handler Tests

```
- GetCreditScoreQueryHandler_BorrowerNotFound_ReturnsFailure
- GetCreditScoreQueryHandler_NoCibilScore_ReturnsSpecificError
- GetCreditScoreQueryHandler_ValidInput_CreatesCreditAssessment
- GetLoanRecommendationsQueryHandler_CachedRecommendations_ReturnsCached
- GetLoanRecommendationsQueryHandler_Expired_GeneratesNew
- SendChatMessageQueryHandler_NewConversation_CreatesConversation
- SendChatMessageQueryHandler_MessageLimitReached_ReturnsError
- SendChatMessageQueryHandler_PiiInMessage_SanitizedBeforeSend
- DetectAnomaliesCommandHandler_TooFewTransactions_ReturnsSkipMessage
- GetFinancialHealthQueryHandler_NoStatement_ReturnsUploadMessage
```

### 23.2 Integration Tests

#### ONNX Model Integration Tests

**File:** `tests/VelocityCredit.IntegrationTests/AI/`

These tests use the ACTUAL ONNX model files (committed to test project or loaded from a shared location):

```
- CreditScoringOnnxModel_LoadsSuccessfully
  → Load model, verify input/output names match expected

- CreditScoringOnnxModel_PredictOnKnownInput_ReturnsExpectedRange
  → Use a hardcoded feature vector with known expected output range

- LoanRecommendationOnnxModel_ReturnsAllFourClasses
  → Output probabilities should sum to ~1.0 for each prediction

- AnomalyDetectionOnnxModel_ReturnsScoreAndLabel
  → Verify output shape and value ranges

- FinancialHealthOnnxModel_ReturnsBinaryProbability
  → Output P(delinquent) in [0, 1]
```

#### API Integration Tests

```
- CreditAssessmentEndpoint_Returns200_WithValidInput
- CreditAssessmentEndpoint_Returns403_WhenAccessingOtherBorrower
- ChatbotEndpoint_Returns200_WithFallbackWhenLlmUnavailable
- RecommendationEndpoint_ReturnsCachedResults_WhenNotExpired
- AnomalyDismissEndpoint_RequiresReason
```

### 23.3 Model Validation Tests (Notebook-Side)

Run in Google Colab as part of model training pipeline:

```
- ONNX output matches Python model predictions (atol=1e-5)
- Input name matches expected ("input" for LightGBM/XGBoost, "float_input" for sklearn RF)
- Output names match expected ("label", "probabilities")
- Model file size < 50MB
- Feature count matches .NET service expectation
- AUC-ROC meets benchmark targets
- No data leakage detected (AUC < 0.99)
```

### 23.4 What NOT to Test

- Do NOT test the internal ML model accuracy in .NET unit tests — that's the notebook's responsibility
- Do NOT test Semantic Kernel internals — mock `IChatCompletionService`
- Do NOT test ONNX Runtime internals — only test our wrapper's behavior

---

## 24. Performance & Optimization

### 24.1 ONNX Inference Performance

| Model | Expected Inference Time | Features | Technique |
|---|---|---|---|
| Credit Scoring (LightGBM) | 2–5ms per prediction | 14 | Singleton session, `ORT_ENABLE_ALL` |
| Loan Recommendation (XGBoost) | 2–5ms per prediction | 8 | Singleton session |
| Anomaly Detection (XGBoost) | 1–3ms per prediction | 16 | Batch inference (multiple transactions) |
| Financial Health (RF) | 3–8ms per prediction | 13 | Singleton session |

**Batch Inference for Anomaly Detection:**
Instead of calling the model per-transaction, batch all transactions into a single `float[N, 16]` tensor:
```csharp
var input = new DenseTensor<float>(new[] { transactions.Count, 16 });
// Fill tensor...
var results = session.Run(new[] { NamedOnnxValue.CreateFromTensor("input", input) });
```
This reduces inference time from N × 3ms to ~5ms (model overhead is per-session-call, not per-sample).

### 24.2 Caching Strategy

| Data | Cache Duration | Cache Key | Invalidation |
|---|---|---|---|
| Loan recommendations | 24 hours | `borrower:{id}:recommendations` | Borrower profile update |
| Financial health assessment | 7 days | `borrower:{id}:health` | New financial statement uploaded |
| Credit assessment | Per-request (no cache) | — | Each request may use different loan params |
| Chatbot FAQ responses | In-memory (app lifetime) | — | App restart |

### 24.3 Memory Optimization

| Concern | Solution |
|---|---|
| ONNX model RAM usage | Each model: 5–30MB in memory. 4 models ≈ 40–120MB total. Acceptable for a single API instance |
| Chat history in Semantic Kernel | Limit to last 20 messages per conversation call (not all 100). Trim oldest messages |
| Large transaction batches | Process in chunks of 1000 transactions max per anomaly detection call |
| SHAP value storage | Compress JSON (remove whitespace). Max 2KB per prediction |

### 24.4 Startup Optimization

ONNX models should be loaded **eagerly** at startup (not lazy):
- Fail fast: if model file is missing, app fails at startup → clear error message
- No cold-start latency on first request
- Model loading takes ~100ms per model (~400ms total) — acceptable for startup

Register a `BackgroundService` or use `IHostedService` to pre-warm sessions:
```csharp
public class AiModelWarmupService : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        // Resolve all AI services to trigger model loading
        // Run a dummy inference to warm JIT
    }
}
```

---

## 25. Observability & Monitoring

### 25.1 Logging

Use the existing structured logging (Serilog/ASP.NET ILogger) patterns:

| Log Event | Level | Fields | When |
|---|---|---|---|
| Model loaded | Information | `ModelName`, `ModelVersion`, `LoadTimeMs`, `Features` | Startup |
| Inference completed | Information | `ModelName`, `InferenceMs`, `BatchSize` | Each prediction |
| Inference failed | Error | `ModelName`, `Exception`, `InputShape` | Model error |
| Chat message sent | Information | `UserId`, `ConversationId`, `TokensUsed`, `ToolsUsed` | Each chat |
| Chat API failed | Warning | `Provider`, `Exception` | LLM API error |
| Anomaly detected | Information | `BorrowerId`, `AlertType`, `Severity`, `AnomalyScore` | Each alert |
| Assessment override | Warning | `AssessmentId`, `AdminId`, `OriginalRisk`, `NewRisk` | Admin override |

**NEVER log:** Message content, feature values, SHAP values, PII, model internals

### 25.2 Metrics (Health Checks)

Add AI model health checks to existing `app.MapHealthChecks()`:

```
/health/ready should include:
  - CreditScoringModelHealthCheck: Is ONNX model loaded and responsive?
  - LoanRecommendationModelHealthCheck: Is ONNX model loaded?
  - AnomalyDetectionModelHealthCheck: Is ONNX model loaded?
  - FinancialHealthModelHealthCheck: Is ONNX model loaded?
  - ChatbotHealthCheck: Is LLM provider reachable? (ping with test message)
```

### 25.3 Chatbot Cost Monitoring

Track token usage per conversation and aggregate monthly:

```
Metrics:
  - chatbot_tokens_total (counter, labels: direction=input|output)
  - chatbot_cost_monthly_usd (gauge)
  - chatbot_conversations_active (gauge)
  - chatbot_tool_invocations (counter, labels: tool_name)

Alerts:
  - Monthly cost > $500 → Alert admin
  - Single conversation > 10K tokens → Suggest conversation reset
  - Error rate > 5% → Investigate LLM provider issues
```

---

## 26. Corner Cases & Edge Conditions

### 26.1 Data Quality Issues

| Issue | Detection | Handling |
|---|---|---|
| **Missing CIBIL score** | `Borrower.CibilScore == null` | Return specific error: "Complete bureau check first" — do NOT use default values |
| **Zero income** | `Borrower.MonthlyIncome == 0` | DTI = 1.0 (max), `log1p(0) = 0`. Valid edge case for students/unemployed |
| **Extreme income** (₹1Cr+) | `MonthlyIncome > 10000000` | Clip to ₹1,00,00,000 in feature mapper. Flag for admin review |
| **Age < 18 or > 100** | Feature mapper validation | Reject with validation error — not eligible for loans |
| **All DPD counts = 0** | Normal scenario | Model handles this — low delinquency features produce low risk |
| **Very high DPD** (100+) | `NumberOfTimes90DaysLate > 20` | Clip to 20 (matching notebook OutlierClipper) |
| **No transactions** for anomaly detection | `transactions.Count < 10` | Skip detection, return: "Insufficient data for anomaly analysis (need 10+ transactions)" |
| **Single transaction** for anomaly detection | `transactions.Count == 1` | Z-score computation not possible — use global baseline or skip |
| **NaN/Inf in feature vector** | Pre-inference validation | Replace NaN with feature's training median, Inf with feature's training max/min (from model registry). Log warning with feature name |

### 26.2 Model Output Issues

| Issue | Detection | Handling |
|---|---|---|
| **P(default) exactly 0 or 1** | `probability == 0.0 || probability == 1.0` | Valid but suspicious — log for review. May indicate feature leakage |
| **Probabilities don't sum to 1** (multi-class) | `abs(sum - 1.0) > 0.01` | Log warning, normalize by dividing each by sum |
| **Model returns NaN** | `float.IsNaN(result)` | Return error: "Model produced invalid output. Contact support." Log as Error |
| **All recommendations same probability** | All 4 classes ≈ 0.25 | Valid (model is uncertain) — return all with "low confidence" note |
| **Anomaly score > 0 for obvious fraud** | Manual review | False negative — log for model retraining pipeline |

### 26.3 Concurrency Issues

| Issue | Mitigation |
|---|---|
| **Two requests for same borrower's credit score** | `InferenceSession.Run()` is thread-safe — both run concurrently. Last one wins for DB persistence (idempotent) |
| **Chat messages out of order** | Use `SentAt` timestamp for ordering, not insertion order |
| **Recommendation cache stale** | 24h TTL + invalidation on profile update. Atomic read-or-generate pattern |

### 26.4 Deployment Edge Cases

| Issue | Mitigation |
|---|---|
| **ONNX model file not deployed** | Fail-fast at startup with clear error message |
| **ONNX Runtime version mismatch** | Pin `Microsoft.ML.OnnxRuntime` to 1.24.4 in `Directory.Packages.props` |
| **Different opset between train and serve** | Always export with `target_opset=13`, verify in model registry |
| **ARM vs x64** | ONNX Runtime has separate packages. Default NuGet is x64. For ARM deployment, use `Microsoft.ML.OnnxRuntime.Managed` |

---

## 27. Implementation Order & Dependencies

### 27.1 Recommended Implementation Sequence

```
Week 1: Foundation
  1. Domain entities + enums (CreditAssessment, AnomalyAlert, etc.)
  2. EF Core configurations + migration
  3. Repository interfaces + implementations
  4. IUnitOfWork extension
  5. Options classes + appsettings.json configuration

Week 2: ML Infrastructure
  6. Install Microsoft.ML.OnnxRuntime NuGet package
  7. Feature mappers (CreditScoring, LoanRecommendation, AnomalyDetection, FinancialHealth)
  8. OnnxCreditScoringService (simplest model — start here)
  9. OnnxLoanRecommendationService
  10. OnnxAnomalyDetectionService
  11. OnnxFinancialHealthService
  12. Model registry setup (model_registry.json + hash verification)

Week 3: CQRS + API
  13. CQRS handlers (GetCreditScoreQuery first)
  14. Risk factor generation rules
  15. Improvement suggestion rules
  16. Financial health recommendation engine
  17. API controllers (AiController, ChatbotController, AdminAiController)
  18. Validators

Week 4: Chatbot
  19. Install Semantic Kernel NuGet packages
  20. ChatbotServiceFactory
  21. Function calling plugins (LoanProduct, Eligibility, FAQ, EMI)
  22. SemanticKernelChatbotService
  23. Chat conversation persistence (ChatConversation, ChatMessage)

Week 5: Frontend
  24. Credit Assessment screen (score gauge, risk factors)
  25. Loan Recommendations screen (product cards)
  26. Financial Insights screen (health gauge, anomaly alerts)
  27. Chatbot widget (floating bubble)
  28. Chatbot full page (conversation list + messages)

Week 6: Admin + Polish
  29. Admin AI Dashboard screen
  30. Credit assessment override flow
  31. Unit tests + integration tests
  32. Performance optimization (batch inference, caching)
  33. Security review (PII filtering, rate limiting)
```

### 27.2 Dependency Graph (Implementation Order)

```
Phase 3 (completed)
    │
    ├─── Domain entities ──┬── Repository interfaces ──┬── EF Configuration ──→ Migration
    │                      │                           │
    │                      └── IUnitOfWork extension    │
    │                                                   │
    ├─── Options classes ──┬── Feature Mappers ──┬── ONNX Services (Singleton)
    │                      │                     │
    │                      │                     ├── Credit Scoring Service
    │                      │                     ├── Loan Recommendation Service
    │                      │                     ├── Anomaly Detection Service
    │                      │                     └── Financial Health Service
    │                      │
    │                      └── Chatbot Options ──→ Semantic Kernel ──→ Plugins ──→ ChatbotService
    │
    ├─── CQRS Handlers ──→ API Controllers ──→ Frontend Screens
    │
    └─── Tests (parallel with each layer)
```

### 27.3 Google Colab Notebook Execution Order

The notebooks should be run BEFORE .NET implementation (to produce ONNX files):

```
1. Phase_4_1_Credit_Scoring_Model_Training.ipynb → credit_scoring_v1.onnx
2. Phase_4_2_Loan_Recommendation_Model_Training.ipynb → loan_recommendation_v1.onnx
3. Phase_4_4a_Spending_Anomaly_Detection.ipynb → anomaly_detection_v1.onnx
4. Colab_4_4b_FinancialHealth_v3.ipynb → financial_health_v3_rf_processed_input.onnx
```

Download ONNX files → Place in `src/VelocityCredit.Infrastructure/AI/Models/` → Verify with integration tests.

---

## 28. Recommendations

### 28.1 Architecture Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 1 | **Start with Credit Scoring (4.1)** — simplest ONNX integration, establishes the pattern for all other models | Must | All other models follow the same ONNX service pattern |
| 2 | **Use Singleton InferenceSession** — never create per-request | Must | 100ms creation cost + thread-safety makes Singleton ideal |
| 3 | **Feature order validation** — add a static assertion that feature vector length matches model's expected input | Must | Silent wrong predictions from misaligned features are the #1 ONNX pitfall |
| 4 | **Configurable thresholds** — all risk/health/anomaly thresholds via `appsettings.json` | Must | Business rules change more often than models |
| 5 | **Model hash verification** at startup — compute SHA-256 of ONNX files, compare against registry | Should | Prevent silent model corruption or tampering |
| 6 | **Chatbot PII filtering** — strip Aadhaar/PAN patterns before LLM calls | Must | Regulatory compliance (IT Act Section 43A) |
| 7 | **Batch anomaly detection** — process all borrower transactions in one ONNX call | Should | 10× faster than per-transaction inference |
| 8 | **Isotonic calibration sidecar** for financial health — export calibration breakpoints from notebook | Should | Uncalibrated RF probabilities are unreliable for threshold-based classification |

### 28.2 Data & Model Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 9 | **Retrain on Indian data in production** — all models except 4.1 use US datasets as prototypes | Must (future) | US data + PPP scaling is a reasonable prototype but not production-grade |
| 10 | **Monitor model drift** — track distribution of predictions monthly | Should | If average P(default) shifts significantly, model may need retraining |
| 11 | **Add a "confidence score"** alongside predictions — flag low-confidence results for manual review | Should | When max class probability < 0.4, flag as "uncertain" |
| 12 | **Implement reject inference** for loan recommendations — handle rejected applicants properly | Future | Currently excluded from training; semi-supervised learning could improve coverage |
| 13 | **Upgrade financial health model to LightGBM** if RF accuracy insufficient | Future | LightGBM benchmark shows 0.82–0.87 vs RF's 0.80–0.85 |
| 14 | **Add Autoencoder** for anomaly detection Phase 2 | Future | Neural network autoencoder can capture complex patterns IF + XGBoost miss |

### 28.3 Frontend Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 15 | **Score gauge animation** — animate from 0 to actual score on load | Should | Better UX, creates engagement |
| 16 | **Color-coded risk indicators** — Green/Yellow/Orange/Red throughout | Must | Immediate visual comprehension |
| 17 | **Chatbot quick actions** — Predefined buttons ("Check Eligibility", "Calculate EMI") below initial message | Should | Reduces typing, guides users to high-value actions |
| 18 | **Mobile-first chatbot** — Ensure widget works well on small screens | Must | Many Indian borrowers are mobile-first |
| 19 | **Offline fallback** for chatbot — show cached FAQ answers when LLM is unavailable | Should | Graceful degradation |
| 20 | **Skeleton loading** for all AI screens — show layout skeleton while waiting for inference | Should | Perceived performance improvement |

### 28.4 Operational Recommendations

| # | Recommendation | Priority | Rationale |
|---|---|---|---|
| 21 | **Set up OpenAI API spend cap** — $100/month initially | Must | Prevent runaway costs from chatbot abuse |
| 22 | **Rate limit chatbot** — 10 msg/min per user | Must | Prevent abuse and cost explosion |
| 23 | **Auto-archive old conversations** — 50 per user max | Should | Database hygiene |
| 24 | **Auto-archive old alerts** — 90 days retention | Should | Database hygiene |
| 25 | **Schedule anomaly detection** as background job (nightly) | Should | Don't block user requests; batch processing is more efficient |
| 26 | **Use Aspire health checks** for model readiness | Should | Dashboard visibility into model loading status |

---

## 29. Glossary

| Term | Definition |
|---|---|
| **AUC-ROC** | Area Under the Receiver Operating Characteristic Curve — measures how well a binary classifier separates classes. 1.0 = perfect, 0.5 = random |
| **CIBIL** | Credit Information Bureau (India) Limited — India's primary credit bureau, maintained by TransUnion CIBIL. Score range 300–900 |
| **CRT** | Content Root Path — `env.ContentRootPath` in ASP.NET Core, the base directory for content files |
| **CV** | Cross-Validation — technique for estimating model performance by splitting data into K folds |
| **DPD** | Days Past Due — number of days a payment is overdue (30 DPD, 60 DPD, 90+ DPD) |
| **DTI** | Debt-to-Income ratio — total monthly EMI obligations divided by monthly income. Below 0.5 is generally healthy |
| **FDB** | Fraud Dataset Benchmark — academic benchmark paper (arXiv 2208.14417) for evaluating fraud detection models |
| **FICO** | Fair Isaac Corporation — US credit scoring system, range 300–850 |
| **IEEE-CIS** | IEEE Computational Intelligence Society — co-sponsor of the fraud detection Kaggle competition |
| **IF** | Isolation Forest — unsupervised anomaly detection algorithm that isolates observations by random partitioning |
| **INR** | Indian Rupee (₹) — currency of India. Use `MoneyConstants.Round()` for 2-decimal rounding |
| **Isotonic Calibration** | Non-parametric probability calibration method that fits a non-decreasing step function to convert raw probabilities to calibrated ones |
| **LightGBM** | Light Gradient Boosting Machine — Microsoft's gradient-boosted tree implementation, optimized for speed |
| **MediatR** | .NET library implementing the Mediator pattern for CQRS. Used for all commands/queries in VelocityCredit |
| **NBFC** | Non-Banking Financial Company — regulated financial institution in India that provides lending services (like VelocityCredit) |
| **ONNX** | Open Neural Network Exchange — open format for representing ML models. Enables training in Python, serving in .NET |
| **Optuna** | Hyperparameter optimization framework for Python ML models |
| **PPP** | Purchasing Power Parity — economic theory that exchange rates should adjust so the same basket of goods costs the same everywhere. PPP factor ≈ 20 for India means $1 has ₹20 of purchasing power |
| **PR-AUC** | Area Under the Precision-Recall Curve — more informative than AUC-ROC for imbalanced datasets |
| **RBI** | Reserve Bank of India — central banking institution and regulator of Indian financial sector |
| **Semantic Kernel** | Microsoft's open-source SDK for integrating LLMs with applications via function calling and plugins |
| **SHAP** | SHapley Additive exPlanations — game-theory-based approach for interpreting ML model predictions. Assigns each feature a contribution to each prediction |
| **SMOTE** | Synthetic Minority Over-sampling Technique — generates synthetic samples for minority classes. NOT used in this project due to extreme imbalance concerns |
| **VelocityCredit Score** | Proprietary credit score (0–1000) derived from `(1 - P(default)) × 1000`. Higher = better creditworthiness |
| **XGBoost** | eXtreme Gradient Boosting — scalable gradient-boosted tree implementation, supports multi-class and GPU acceleration |

---

## End of Phase 4 Detailed Plan

This five-document plan covers every aspect needed to implement Phase 4: AI Features. The documents should be read in order (01 → 05) and referenced during implementation.

**Key implementation file counts:**
- Domain entities: 6 new (CreditAssessment, LoanRecommendation, ChatConversation, ChatMessage, AnomalyAlert, FinancialHealthAssessment)
- Enums: 7 new (RiskLevel, HealthCategory, AnomalyAlertType, AlertSeverity, AlertStatus, ConversationStatus, ChatRole)
- Value objects: 3 new (CreditScoringFeatures, TransactionFeatures, FinancialHealthFeatures)
- Service interfaces: 5 new (ICreditScoringService, ILoanRecommendationService, IAnomalyDetectionService, IFinancialHealthService, IChatbotService)
- Infrastructure services: 5 new (4 ONNX + 1 Semantic Kernel)
- Feature mappers: 4 new
- CQRS handlers: 8+ new (queries + commands)
- Repositories: 5 new
- API controllers: 2 new (AiController, ChatbotController) + 1 admin (AdminAiController)
- Frontend screens: 5 new + 1 admin
- EF migration: 1 (AddAiFeatureEntities)
- ONNX models: 4 files (~40–120MB total)
- NuGet packages: 3 new (Microsoft.ML.OnnxRuntime, Microsoft.SemanticKernel, Microsoft.SemanticKernel.Connectors.OpenAI)
