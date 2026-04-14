# Phase 4: Infrastructure & Integration Layer

> **Part 3 of 5** — Covers ONNX Runtime Integration, Semantic Kernel Chatbot Implementation, DI Registration, Configuration, Feature Mappers, Model Registry, and Repository Specifications.
>
> **Prerequisite:** Read [01-OVERVIEW_AND_ML_MODELS.md](01-OVERVIEW_AND_ML_MODELS.md) and [02-DOMAIN_AND_APPLICATION.md](02-DOMAIN_AND_APPLICATION.md) first.

---

## Table of Contents

8. [ONNX Runtime Integration — Credit Scoring](#8-onnx-runtime-integration--credit-scoring)
9. [ONNX Runtime Integration — Loan Recommendations](#9-onnx-runtime-integration--loan-recommendations)
10. [ONNX Runtime Integration — Anomaly Detection](#10-onnx-runtime-integration--anomaly-detection)
11. [ONNX Runtime Integration — Financial Health](#11-onnx-runtime-integration--financial-health)
12. [Feature Mappers](#12-feature-mappers)
13. [Semantic Kernel Chatbot Implementation](#13-semantic-kernel-chatbot-implementation)
14. [DI Registration & Configuration](#14-di-registration--configuration)
15. [Repository Interfaces & Implementations](#15-repository-interfaces--implementations)
16. [EF Core Configuration & Migrations](#16-ef-core-configuration--migrations)
17. [Model Registry & Versioning](#17-model-registry--versioning)

---

## 8. ONNX Runtime Integration — Credit Scoring

### 8.1 Service Implementation

**File:** `VelocityCredit.Infrastructure/AI/OnnxCreditScoringService.cs`

**Registration:** Singleton — `InferenceSession` is expensive to create (~100ms for model load) but thread-safe for concurrent `Run()` calls.

**Key Implementation Details:**

1. **Model Path Resolution:**
   - Primary: `AppContext.BaseDirectory` / `AI:ModelsPath` / `AI:CreditScoringModel` (from config)
   - Fallback: `env.ContentRootPath` / config path (local development)
   - If neither exists: throw `FileNotFoundException` with clear message

2. **Session Options:**
   - `InterOpNumThreads = 1` (safer default to avoid CPU oversubscription under concurrent load)
   - `IntraOpNumThreads = Environment.ProcessorCount` (or make configurable via `AI:IntraOpThreads` setting)
   - `GraphOptimizationLevel = ORT_ENABLE_ALL` (folds constants, eliminates dead nodes)
   - Thread counts should be validated with load testing and tuned per deployment host size

3. **Feature Vector Construction:**
   Must match EXACT column order from training notebook. For the CIBIL dataset (14 features):
   ```
   float[14]: [
     log_monthly_income,         // MathF.Log(1 + (float)income)
     employment_stability,       // CategorizeEmploymentStability(years)
     estimated_dti,              // (float)dtiRatio
     age_band,                   // CategorizeAge(age) → 0-4
     has_existing_emi,           // existingEmi > 0 ? 1f : 0f
     total_delinquencies,        // sum of DPD counts
     has_delinquency,            // total_delinquencies > 0 ? 1f : 0f
     active_ratio,               // activeTL / (totalTL + 1)
     unsecured_ratio,            // unsecuredTL / (unsecuredTL + securedTL + 1)
     credit_mix_count,           // count of non-zero TL types
     log_total_inquiries,        // MathF.Log(1 + totalEnquiries)
     education_encoded,          // 0-4
     marital_encoded,            // 0-1
     gender_encoded              // 0-1
   ]
   ```

4. **Output Parsing:**
   - LightGBM ONNX output: `probabilities` is a sequence of maps
   - Extract: `probabilities[0][1]` → P(default)
   - `label` output: predicted class (0 or 1) — verify matches probability threshold

5. **Risk Category Mapping:**
   ```
   P(default) < thresholds.Low   → "Low"
   P(default) < thresholds.Medium → "Medium"
   P(default) < thresholds.High   → "High"
   else                           → "VeryHigh"
   ```

6. **Feature Importance (SHAP proxy):**
   - At inference time, SHAP values are not available (ONNX doesn't include them)
   - Instead, store the **input feature values** as importance proxies
   - For production SHAP: either run SHAP server-side (heavy) or precompute per-feature-range SHAP tables

### 8.2 Thread Safety

`InferenceSession.Run()` is thread-safe for concurrent invocations. Do NOT create a new session per request — this would cause ~100ms overhead per call and memory leaks.

```
Thread 1: session.Run(input1) ──────────┐
Thread 2: session.Run(input2) ────────┐ │  ← All safe, concurrent
Thread 3: session.Run(input3) ──────┐ │ │
                                    ▼ ▼ ▼
                              InferenceSession (singleton)
                                    │
                              ONNX Model (read-only)
```

### 8.3 IDisposable

The service MUST implement `IDisposable` to release the ONNX session on shutdown:
```csharp
public void Dispose() => _session.Dispose();
```

DI will call Dispose when the Singleton is released at app shutdown.

---

## 9. ONNX Runtime Integration — Loan Recommendations

### 9.1 Service Implementation

**File:** `VelocityCredit.Infrastructure/AI/OnnxLoanRecommendationService.cs`

**Registration:** Singleton

**Feature Vector (8 features, matching XGBoost training):**
```
float[8]: [
  cibil_normalized,     // CibilScore / 900f
  log_income,           // MathF.Log(1 + (float)MonthlyIncome)
  dti_india,            // (float)DtiRatio (0-1)
  employment_type,      // (float)EmploymentType (0-5)
  loan_to_income,       // LoanAmount / (MonthlyIncome * 12)
  int_rate_india,       // Product interest rate (10-24%)
  grade_encoded,        // CIBIL band → grade (A=6 ... G=0)
  has_existing_debt     // ExistingEmiAmount > 0 ? 1f : 0f
]
```

**Output Parsing:**
- XGBoost multi-class: `probabilities` is a 2D tensor `float[N, 4]` where columns are `[P(Personal), P(Business), P(Education), P(Emergency)]`
- In .NET, read as `ReadOnlySpan<float>` from `OrtValue`, index: `probabilities[0..4]` for first sample
- Sort by probability descending
- Map class indices to `LoanProductType` enum names
- Return top-3 (or all 4) recommendations

### 9.2 Grade Encoding from CIBIL Score

Since the training data used Lending Club grades (A–G), map CIBIL score to equivalent grade:

```
CIBIL 850–900 → A (6)
CIBIL 750–849 → B (5)
CIBIL 700–749 → C (4)
CIBIL 650–699 → D (3)
CIBIL 550–649 → E (2)
CIBIL 400–549 → F (1)
CIBIL 300–399 → G (0)
```

### 9.3 Eligibility Post-Filter

After model inference, check each recommended product against business rules:

```
For each recommendation:
  1. Load LoanProduct from DB
  2. Check: CibilScore >= Product.MinCibilScore?
  3. Check: MonthlyIncome >= Product.MinMonthlyIncome?
  4. Check: DtiRatio < Product.MaxDtiRatio?
  5. If all pass → IsEligible = true
  6. If any fail → IsEligible = false, IneligibilityReason = "CIBIL score below minimum (650 required, yours is 590)"
```

---

## 10. ONNX Runtime Integration — Anomaly Detection

### 10.1 Service Implementation

**File:** `VelocityCredit.Infrastructure/AI/OnnxAnomalyDetectionService.cs`

**Registration:** Singleton

**Architecture:**
The ONNX model is the XGBoost classifier trained WITH Isolation Forest scores. In .NET, we have two options:

**Option A (Recommended): XGBoost-only ONNX with default iso_score**
- Export only the XGBoost model to ONNX (16 features including iso_score)
- In .NET, set `iso_score = 0` (default) for all transactions
- The model is robust to this because top SHAP features (`amount_log`, `card_txn_count`, `hour`) have .NET equivalents
- Simpler deployment, single ONNX model

**Option B (Advanced): Dual ONNX models**
- Export both Isolation Forest and XGBoost as separate ONNX models
- In .NET, run IF first to get `decision_function()` scores, then feed to XGBoost
- More accurate but more complex (two model loads, two inference calls)

**Recommendation:** Start with Option A. If accuracy degrades significantly without IF scores, switch to Option B.

### 10.2 Feature Vector Construction (16 features)

Uses the `FeatureMapper` class to convert `TransactionFeatures` → `float[16]`:

```
float[16]: [
  amount_log,               // MathF.Log(1 + (float)Amount)
  is_high_amount,           // AmountZScore > 2.0 ? 1f : 0f
  is_round_amount,          // (float)Amount % 100 == 0 ? 1f : 0f
  hour,                     // (float)Hour (0-23)
  day_of_week,              // (float)DayOfWeek (0-6)
  is_night,                 // IsNight ? 1f : 0f
  product_encoded,          // ChannelEncoded remap: UPI→0, NEFT→1, IMPS→2, RTGS→3, Card→4
  card_brand_encoded,       // Default 0 (not available in app context)
  card_type_encoded,        // ChannelEncoded derive: UPI/NEFT=0 (debit-like), Card=1 (credit-like)
  email_domain_encoded,     // Default 0 (not applicable)
  device_type_encoded,      // Default 0 (not available)
  match_m4_encoded,         // Default 0 (not available)
  addr_count,               // Default 1 (from user profile)
  card_txn_count,           // TransactionCount24h
  days_since_first,         // (today - registrationDate).TotalDays
  iso_score                 // Default 0 (Option A) or IF model output (Option B)
]
```

### 10.3 SHAP-Based Explanation Generation

Since ONNX doesn't include SHAP, generate explanations heuristically from feature values:

```
If amount_log is high AND is_high_amount = 1:
  → "Unusually large transaction amount (₹{amount:N0})"

If is_night = 1:
  → "Transaction at unusual time ({hour}:00, nighttime)"

If card_txn_count is high (> 20 in 24h):
  → "High transaction frequency ({count} transactions in 24 hours)"

If is_round_amount = 1 AND amount > threshold:
  → "Large round-number transaction (₹{amount:N0})"
```

**For production SHAP:** Run a separate SHAP computation service (Python microservice or precomputed lookup tables) to provide exact per-feature attributions.

---

## 11. ONNX Runtime Integration — Financial Health

### 11.1 Service Implementation

**File:** `VelocityCredit.Infrastructure/AI/OnnxFinancialHealthService.cs`

**Registration:** Singleton

### 11.2 Feature Preprocessing Pipeline (Replicated from Notebook)

The ONNX model (`financial_health_v3_rf_processed_input.onnx`) expects **preprocessed** features. The isotonic calibration and 3-class mapping are NOT in the ONNX — they MUST be replicated in .NET.

**Step 1: Clip Outliers (matching notebook `OutlierClipper`)**
```
CreditUtilization: clip [0, 1.5]
DebtToIncomeRatio: clip [0, 3.0]
PastDue30_59: clip [0, 20]
PastDue60_89: clip [0, 20]
PastDue90Plus: clip [0, 20]
```

**Step 2: Derived Features (matching notebook `FeatureEngineer`)**
```
MonthlyIncomeLog = MathF.Log(1 + Math.Max(MonthlyIncome, 0))
TotalPastDue = PastDue30_59 + PastDue60_89 + PastDue90Plus
HasPastDue = TotalPastDue > 0 ? 1 : 0
```

**Step 3: Feature Vector (13 features, EXACT order)**
```
float[13]: [
  credit_utilization,         // clipped [0, 1.5]
  (float)age,
  debt_to_income,             // clipped [0, 3.0]
  monthly_income,             // raw (before log — imputation in model handles this)
  (float)open_credit_lines,
  (float)real_estate_loans,
  (float)dependents,
  (float)past_due_30_59,      // clipped [0, 20]
  (float)past_due_60_89,      // clipped [0, 20]
  (float)past_due_90_plus,    // clipped [0, 20]
  monthly_income_log,         // derived
  (float)total_past_due,      // derived
  (float)has_past_due         // derived
]
```

> **IMPORTANT:** The feature order must match the notebook's `feature_columns` list exactly. Mismatch causes silent wrong predictions (no runtime error).

### 11.3 Post-ONNX Processing

**Isotonic Calibration:**

The ONNX model outputs raw Random Forest probabilities. These are often poorly calibrated. The notebook's `CalibratedClassifierCV` isotonic calibration is NOT included in the ONNX export — it must be replicated.

**Options:**
1. **Export calibration mapping** from notebook as JSON (`calibrator.X_thresholds_`, `calibrator.y_thresholds_`) → load in .NET → apply piecewise linear interpolation
2. **Skip calibration** for MVP — RF probabilities are reasonably calibrated. Note this in model metadata.
3. **Export the calibrated pipeline** to ONNX (may require custom converter)

**Recommended approach:** Option 1 for production accuracy. Store isotonic breakpoints in `appsettings.json` or a sidecar JSON file. Implement `IsotonicCalibrator` class with `Calibrate(float rawProba) → float calibratedProba`.

**3-Class Threshold Mapping:**
```
CalibratedP(delinquent) < HealthyThreshold (default 0.10)  → Healthy
CalibratedP(delinquent) < AtRiskThreshold (default 0.50)   → AtRisk
CalibratedP(delinquent) ≥ AtRiskThreshold                  → Critical

HealthScore = (int)(100 * (1 - CalibratedP(delinquent)))
```

---

## 12. Feature Mappers

### 12.1 CreditScoringFeatureMapper

**File:** `VelocityCredit.Infrastructure/AI/Mappers/CreditScoringFeatureMapper.cs`

Converts `CreditScoringFeatures` (value object) → `float[]` for ONNX model input.

**Key responsibilities:**
- Category encoding (age → band, employment → stability level)
- Log transforms (`log1p` for income, inquiries)
- Ratio computations (DTI, active ratio, unsecured ratio)
- Null/missing value handling (use safe defaults: 0 for missing, median for income)
- Validate feature count matches model's expected input dimension

**Edge Cases:**
- `MonthlyIncome = 0` → `log1p(0) = 0`, DTI = 1.0 (max)
- `TotalTL = 0` → `active_ratio = 0` (denominator guard +1)
- `CIBIL score unavailable` → Should not reach mapper (validated in handler)

### 12.2 AnomalyDetectionFeatureMapper

**File:** `VelocityCredit.Infrastructure/AI/Mappers/AnomalyDetectionFeatureMapper.cs`

Converts `TransactionFeatures` → `float[16]` for ONNX model input.

**Key responsibilities:**
- Map application-level features to IEEE-CIS-trained model features
- Fill unavailable features with sensible defaults (0)
- Channel → product_encoded remapping (UPI/NEFT/IMPS/RTGS/Card)
- Compute `days_since_first` from user registration date

### 12.3 FinancialHealthFeatureMapper

**File:** `VelocityCredit.Infrastructure/AI/Mappers/FinancialHealthFeatureMapper.cs`

Converts `FinancialHealthFeatures` → `float[13]` for ONNX model input.

**Key responsibilities:**
- Clip outliers to domain bounds
- Compute derived features (log income, total past due, has past due)
- Ensure EXACT feature order matching notebook

### 12.4 LoanRecommendationFeatureMapper

**File:** `VelocityCredit.Infrastructure/AI/Mappers/LoanRecommendationFeatureMapper.cs`

Converts `LoanRecommendationFeatures` → `float[8]` for ONNX model input.

**Key responsibilities:**
- CIBIL score normalization (/ 900f)
- Log transform for income (`log1p`)
- Grade encoding from CIBIL score band (see §9.2)
- Validate feature count matches model's expected input dimension (8)

---

## 13. Semantic Kernel Chatbot Implementation

### 13.1 NuGet Packages

Add to `Directory.Packages.props` (central package management):

```xml
<!-- AI / Semantic Kernel -->
<PackageVersion Include="Microsoft.SemanticKernel" Version="1.74.0" />
<PackageVersion Include="Microsoft.SemanticKernel.Connectors.OpenAI" Version="1.74.0" />

<!-- ONNX Runtime (for ML models) -->
<PackageVersion Include="Microsoft.ML.OnnxRuntime" Version="1.24.4" />
```

### 13.2 Kernel Factory

**File:** `VelocityCredit.Infrastructure/AI/ChatbotServiceFactory.cs`

Creates and configures the Semantic Kernel instance with:
1. **Chat completion** service (OpenAI GPT-5.4-nano or Ollama)
2. **Function-calling plugins** registered from DI-resolved instances

**Plugin Registration:**
```
kernel.Plugins.Add(LoanProductPlugin)       → GetLoanProducts(), GetLoanProductDetails()
kernel.Plugins.Add(EligibilityPlugin)       → CheckEligibility()
kernel.Plugins.Add(FaqPlugin)               → SearchFaq()
kernel.Plugins.Add(EmiCalculatorPlugin)     → CalculateEmi()
```

### 13.3 Plugin Implementations

Each plugin is a thin MediatR adapter — no business logic duplication:

**LoanProductPlugin:**
- `[KernelFunction("get_loan_products")]` → Sends `GetLoanProductsQuery` via MediatR
- `[KernelFunction("get_loan_product_details")]` → Sends `GetLoanProductByCodeQuery`
- Returns JSON-serialized product data for the LLM to format

**EligibilityPlugin:**
- `[KernelFunction("check_eligibility")]` → Sends `CheckProductEligibilityQuery`
- Parameters: borrowerId, productCode, loanAmount, tenureMonths
- Returns eligibility result with reasons

**FaqPlugin:**
- `[KernelFunction("search_faq")]` → In-memory keyword matching (no MediatR)
- `Dictionary<string, string>` with 50+ FAQ entries covering:
  - Document requirements per product type
  - CIBIL score requirements
  - Processing timelines
  - Interest rate ranges
  - Prepayment policies
  - DTI explanation
  - EMI calculation formula
  - Missed payment consequences
- Keyword overlap scoring: `queryWords.Intersect(keyWords).Count() / queryWords.Length`

**EmiCalculatorPlugin:**
- `[KernelFunction("calculate_emi")]` → Pure math, no external dependencies
- Formula: `EMI = P × r × (1+r)^n / ((1+r)^n - 1)`
- Returns EMI, total payable, total interest in ₹ with Indian numbering

### 13.4 Chatbot Service

**File:** `VelocityCredit.Infrastructure/AI/SemanticKernelChatbotService.cs`

**Key implementation details:**
- Creates `ChatHistory` with system prompt
- Restores conversation history from request
- Uses `ToolCallBehavior.AutoInvokeKernelFunctions` — LLM decides when to call tools
- `MaxTokens = 1024`, `Temperature = 0.3` (low for factual responses)
- Captures tool usage metadata from response
- Error handling: catches `HttpRequestException` for LLM API failures → returns friendly fallback

### 13.5 Development Configuration (Ollama)

For local development without OpenAI API costs:

```json
{
  "AI": {
    "Chatbot": {
      "Provider": "Ollama",
      "OllamaEndpoint": "http://localhost:11434",
      "OllamaModel": "llama3.1:8b"
    }
  }
}
```

The factory switches to Ollama for local development. Since Ollama exposes an OpenAI-compatible API endpoint, the implementation uses `Microsoft.SemanticKernel.Connectors.OpenAI` with a custom base URL pointing to Ollama's endpoint (`http://localhost:11434/v1`). No additional `Connectors.Ollama` NuGet package is required — the existing `Microsoft.SemanticKernel.Connectors.OpenAI` connector works with Ollama's OpenAI-compatible API when configured with the Ollama endpoint and a placeholder API key.

---

## 14. DI Registration & Configuration

### 14.1 Service Registration

**File:** `VelocityCredit.Infrastructure/DependencyInjection.cs` (extend existing)

```
// AI Services — Phase 4
// All ONNX services registered as Singleton (InferenceSession thread-safe)
services.AddSingleton<ICreditScoringService, OnnxCreditScoringService>();
services.AddSingleton<ILoanRecommendationService, OnnxLoanRecommendationService>();
services.AddSingleton<IAnomalyDetectionService, OnnxAnomalyDetectionService>();
services.AddSingleton<IFinancialHealthService, OnnxFinancialHealthService>();

// Chatbot — Scoped (per-request conversation context)
services.AddScoped<IChatbotService, SemanticKernelChatbotService>();

// Feature Mappers — Singleton (stateless)
services.AddSingleton<CreditScoringFeatureMapper>();
services.AddSingleton<LoanRecommendationFeatureMapper>();
services.AddSingleton<AnomalyDetectionFeatureMapper>();
services.AddSingleton<FinancialHealthFeatureMapper>();

// Configuration
services.Configure<AiOptions>(configuration.GetSection("AI"));
services.Configure<CreditScoringOptions>(configuration.GetSection("AI:CreditScoring"));
services.Configure<LoanRecommendationOptions>(configuration.GetSection("AI:LoanRecommendation"));
services.Configure<FinancialHealthOptions>(configuration.GetSection("AI:FinancialHealth"));
services.Configure<AnomalyDetectionOptions>(configuration.GetSection("AI:AnomalyDetection"));
services.Configure<ChatbotOptions>(configuration.GetSection("AI:Chatbot"));
```

### 14.2 Options Classes

```csharp
public class AiOptions
{
    public string ModelsPath { get; set; } = "AI/Models";
    public CreditScoringOptions CreditScoring { get; set; } = new();
    public FinancialHealthOptions FinancialHealth { get; set; } = new();
    public AnomalyDetectionOptions AnomalyDetection { get; set; } = new();
    public LoanRecommendationOptions LoanRecommendation { get; set; } = new();
    public ChatbotOptions Chatbot { get; set; } = new();
}

public class CreditScoringOptions
{
    public string ModelPath { get; set; } = "AI/Models/credit_scoring_v1.onnx";
    public RiskThresholdOptions RiskThresholds { get; set; } = new();
}

public class RiskThresholdOptions
{
    public decimal Low { get; set; } = 0.15m;
    public decimal Medium { get; set; } = 0.35m;
    public decimal High { get; set; } = 0.60m;
}

public class FinancialHealthOptions
{
    public string ModelPath { get; set; } = "AI/Models/financial_health_v3_rf_processed_input.onnx";
    public decimal HealthyThreshold { get; set; } = 0.10m;
    public decimal AtRiskThreshold { get; set; } = 0.50m;
}

public class AnomalyDetectionOptions
{
    public string ModelPath { get; set; } = "AI/Models/anomaly_detection_v1.onnx";
    public float AnomalyScoreThreshold { get; set; } = -0.5f;
    public int MaxAlertsPerBorrower { get; set; } = 100;
}

public class LoanRecommendationOptions
{
    public string ModelPath { get; set; } = "AI/Models/loan_recommendation_v1.onnx";
    public int RecommendationExpiryHours { get; set; } = 24;
    public float MinProbabilityThreshold { get; set; } = 0.05f;
}

public class ChatbotOptions
{
    public string Provider { get; set; } = "OpenAI";  // "OpenAI" or "Ollama"
    public string ModelId { get; set; } = "gpt-5.4-nano";
    public int MaxTokens { get; set; } = 1024;
    public float Temperature { get; set; } = 0.3f;
    public int MaxMessagesPerConversation { get; set; } = 100;
    public int MaxConversationsPerUser { get; set; } = 50;
    public string? OllamaEndpoint { get; set; }
    public string? OllamaModel { get; set; }
}
```

### 14.3 ONNX Model File Deployment

ONNX model files must be copied to the output directory:

**Option A: MSBuild Copy (recommended for development)**
```xml
<!-- In VelocityCredit.Api.csproj -->
<ItemGroup>
  <None Include="AI\Models\*.onnx" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

**Option B: Content files (for NuGet packaging)**
```xml
<ItemGroup>
  <Content Include="AI\Models\*.onnx">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </Content>
</ItemGroup>
```

**File structure:**
```
src/VelocityCredit.Api/
├── AI/
│   └── Models/
│       ├── credit_scoring_v1.onnx
│       ├── loan_recommendation_v1.onnx
│       ├── anomaly_detection_v1.onnx
│       ├── financial_health_v3_rf_processed_input.onnx
│       └── model_registry.json
```

---

## 15. Repository Interfaces & Implementations

### 15.1 ICreditAssessmentRepository

**File:** `VelocityCredit.Application/Abstractions/ICreditAssessmentRepository.cs`

```
Methods:
- GetByIdAsync(Guid id, CancellationToken ct) → CreditAssessment?
- GetLatestByBorrowerIdAsync(Guid borrowerId, CancellationToken ct) → CreditAssessment?
- GetByLoanApplicationIdAsync(Guid applicationId, CancellationToken ct) → CreditAssessment?
- AddAsync(CreditAssessment entity, CancellationToken ct) → void
```

### 15.2 ILoanRecommendationRepository

```
Methods:
- GetLatestByBorrowerIdAsync(Guid borrowerId, CancellationToken ct) → LoanRecommendation?
- AddAsync(LoanRecommendation entity, CancellationToken ct) → void
```

### 15.3 IChatConversationRepository

```
Methods:
- GetByIdAsync(Guid id, CancellationToken ct) → ChatConversation?
- GetByUserIdAsync(string userId, int page, int pageSize, CancellationToken ct) → PagedList<ChatConversation>
- GetConversationCountAsync(string userId, CancellationToken ct) → int
- AddAsync(ChatConversation entity, CancellationToken ct) → void
- AddMessageAsync(ChatMessage message, CancellationToken ct) → void
- GetMessagesAsync(Guid conversationId, int page, int pageSize, CancellationToken ct) → PagedList<ChatMessage>
```

### 15.4 IAnomalyAlertRepository

```
Methods:
- GetByIdAsync(Guid id, CancellationToken ct) → AnomalyAlert?
- GetByBorrowerIdAsync(Guid borrowerId, AlertStatus? status, int page, int pageSize, CancellationToken ct) → PagedList<AnomalyAlert>
- GetActiveCountAsync(Guid borrowerId, CancellationToken ct) → int
- AddRangeAsync(IEnumerable<AnomalyAlert> alerts, CancellationToken ct) → void
```

### 15.5 IFinancialHealthAssessmentRepository

```
Methods:
- GetLatestByBorrowerIdAsync(Guid borrowerId, CancellationToken ct) → FinancialHealthAssessment?
- AddAsync(FinancialHealthAssessment entity, CancellationToken ct) → void
```

### 15.6 IUnitOfWork Extension

Add to existing `IUnitOfWork.cs`:

```
// ── Phase 4: AI ──────────────────────────────────────────────────────
ICreditAssessmentRepository CreditAssessments { get; }
ILoanRecommendationRepository LoanRecommendations { get; }
IChatConversationRepository ChatConversations { get; }
IAnomalyAlertRepository AnomalyAlerts { get; }
IFinancialHealthAssessmentRepository FinancialHealthAssessments { get; }
```

---

## 16. EF Core Configuration & Migrations

### 16.1 Entity Configuration

**CreditAssessment:**
```
Table: "CreditAssessments"
PK: Id (Guid)
FK: BorrowerId → Borrowers, LoanApplicationId → LoanApplications (optional), LoanProductId → LoanProducts (optional)
Indexes:
  - IX_CreditAssessment_BorrowerId (non-unique, includes AssessedAt DESC for latest query)
  - IX_CreditAssessment_LoanApplicationId (unique, filtered: IsDeleted = false)
Properties:
  - DefaultProbability: decimal(18,6)
  - VelocityScore: int
  - RiskLevel: nvarchar(20) (enum → string conversion)
  - RiskFactors: nvarchar(max) (JSON)
  - FeatureImportance: nvarchar(max) (JSON)
  - ImprovementSuggestions: nvarchar(max) (JSON)
  - ModelVersion: nvarchar(50)
  - AssessedAt: datetimeoffset
```

**ChatConversation:**
```
Table: "ChatConversations"
PK: Id (Guid)
Indexes:
  - IX_ChatConversation_UserId_LastMessageAt (non-unique, for listing)
Properties:
  - UserId: nvarchar(450) (matches AspNetUsers.Id)
  - Title: nvarchar(100)
  - Status: nvarchar(20)
```

**ChatMessage:**
```
Table: "ChatMessages"
PK: Id (Guid)
FK: ConversationId → ChatConversations (cascade delete)
Indexes:
  - IX_ChatMessage_ConversationId_SentAt (non-unique, for pagination)
Properties:
  - Role: nvarchar(20) (enum → string)
  - Content: nvarchar(max)
  - ToolsUsed: nvarchar(max) (nullable JSON)
  - TokensUsed: int (nullable)
  - SentAt: datetimeoffset
```

**AnomalyAlert:**
```
Table: "AnomalyAlerts"
PK: Id (Guid)
FK: BorrowerId → Borrowers, TransactionRecordId → TransactionRecords (optional)
Indexes:
  - IX_AnomalyAlert_BorrowerId_Status (non-unique, filtered: Status != Dismissed)
  - IX_AnomalyAlert_DetectedAt (non-unique, for date-range queries)
Properties:
  - AlertType: nvarchar(30) (enum → string)
  - Severity: nvarchar(10) (enum → string)
  - AnomalyScore: real (float)
  - ShapExplanation: nvarchar(max) (JSON)
  - Status: nvarchar(20) (enum → string)
```

**FinancialHealthAssessment:**
```
Table: "FinancialHealthAssessments"
PK: Id (Guid)
FK: BorrowerId → Borrowers, FinancialStatementId → FinancialStatements (optional)
Indexes:
  - IX_FinancialHealthAssessment_BorrowerId_AssessedAt (non-unique, DESC)
Properties:
  - DefaultProbability: decimal(18,6)
  - HealthCategory: nvarchar(20) (enum → string, derived from DefaultProbability via thresholds)
  - HealthScore: int (computed as (int)(100 * (1 - DefaultProbability)))
  - Recommendations: nvarchar(max) (JSON)
  - ShapValues: nvarchar(max) (JSON)
  - ThresholdsUsed: nvarchar(200) (JSON)
```

**LoanRecommendation:**
```
Table: "LoanRecommendations"
PK: Id (Guid)
FK: BorrowerId → Borrowers
Indexes:
  - IX_LoanRecommendation_BorrowerId_GeneratedAt (non-unique, DESC for latest query)
Properties:
  - Recommendations: nvarchar(max) (JSON array of RecommendationItem)
  - ModelVersion: nvarchar(50)
  - ModelName: nvarchar(100)
  - GeneratedAt: datetimeoffset
  - ExpiresAt: datetimeoffset
```

### 16.2 Migration Strategy

Single migration for all Phase 4 entities:
```
Migration name: AddAiFeatureEntities
Tables created: CreditAssessments, LoanRecommendations, ChatConversations, ChatMessages, AnomalyAlerts, FinancialHealthAssessments
```

---

## 17. Model Registry & Versioning

### 17.1 Model Registry File

**File:** `AI/Models/model_registry.json`

```json
{
  "models": [
    {
      "name": "credit_scoring",
      "version": "v1",
      "file": "credit_scoring_v1.onnx",
      "trainedOn": "2026-04-14",
      "dataset": "CreditRiskModelling-CIBIL",
      "records": 51336,
      "metrics": {
        "auc_roc": 0.8196,
        "f1_default": 0.60,
        "precision_default": 0.50,
        "recall_default": 0.74
      },
      "features": 14,
      "inputName": "input",
      "inputShape": [-1, 14],
      "outputNames": ["label", "probabilities"],
      "outputFormat": "label=tensor(int64), probabilities=seq(map(int64,tensor(float)))"
    },
    {
      "name": "loan_recommendation",
      "version": "v1",
      "file": "loan_recommendation_v1.onnx",
      "trainedOn": "2026-04-14",
      "dataset": "LendingClub-IndiaPreprocessed",
      "records": 2260664,
      "metrics": {
        "accuracy": 0.9244,
        "balanced_accuracy": 0.3530,
        "macro_f1": 0.2839,
        "weighted_f1": 0.9399
      },
      "features": 8,
      "inputName": "input",
      "inputShape": [-1, 8],
      "outputNames": ["label", "probabilities"],
      "outputFormat": "label=tensor(int64), probabilities=tensor(float)[N,4]",
      "note": "Prototype — proxy labels from US data; retrain on real Indian data for production"
    },
    {
      "name": "anomaly_detection",
      "version": "v1",
      "file": "anomaly_detection_v1.onnx",
      "trainedOn": "2026-04-14",
      "dataset": "IEEE-CIS-FraudDetection",
      "records": 183286,
      "metrics": {
        "roc_auc": 0.8420,
        "pr_auc": 0.4541,
        "precision": 0.1733,
        "recall": 0.6324,
        "f1": 0.2720
      },
      "features": 16,
      "inputName": "input",
      "inputShape": [-1, 16],
      "outputNames": ["label", "probabilities"],
      "outputFormat": "label=tensor(int64), probabilities=tensor(float)[N,2]"
    },
    {
      "name": "financial_health",
      "version": "v3",
      "file": "financial_health_v3_rf_processed_input.onnx",
      "trainedOn": "2026-04-14",
      "dataset": "GiveMeSomeCredit",
      "records": 150000,
      "metrics": {
        "roc_auc": 0.8645,
        "pr_auc": 0.3871,
        "brier_score": 0.0496,
        "precision_delinquent_t021": 0.3882,
        "recall_delinquent_t021": 0.4928,
        "f1_delinquent_t021": 0.4343
      },
      "features": 13,
      "inputName": "float_input",
      "inputShape": [-1, 13],
      "outputNames": ["label", "probabilities"],
      "outputFormat": "label=tensor(int64), probabilities=tensor(float)[N,2] where [P(non-delinquent), P(delinquent)]",
      "postProcessing": "isotonic_calibration (optional) + 3-class threshold mapping (Healthy<0.10, AtRisk<0.50, Critical≥0.50)"
    }
  ]
}
```

### 17.2 Model Versioning Strategy

```
AI/Models/
├── credit_scoring_v1.onnx                      ← Current production
├── credit_scoring_v2.onnx                      ← Candidate (A/B test)
├── loan_recommendation_v1.onnx
├── anomaly_detection_v1.onnx
├── financial_health_v3_rf_processed_input.onnx
└── model_registry.json                         ← Metadata + metrics
```

**Versioning rules:**
- Model file names include version: `{model_name}_v{N}.onnx`
- `model_registry.json` tracks active version per model
- A/B testing: configure two versions in options, route by feature flag
- Rolling deployment: update config to point to new version → restart API pod → old session disposed, new loaded

---

## Next Document

Continue to [04-API_AND_FRONTEND.md](04-API_AND_FRONTEND.md) for API endpoint specifications, controller implementations, admin API, and all 5 frontend screens.
