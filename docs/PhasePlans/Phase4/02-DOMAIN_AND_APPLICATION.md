# Phase 4: Domain Model & Application Layer

> **Part 2 of 5** — Covers Domain Entities, Enums, Value Objects, Domain Rules, CQRS Handlers, Validators, DTOs, and Service Interface Specifications.
>
> **Prerequisite:** Read [01-OVERVIEW_AND_ML_MODELS.md](01-OVERVIEW_AND_ML_MODELS.md) first for ML model specifications and dataset details.

---

## Table of Contents

1. [Domain Model — Entities](#1-domain-model--entities)
2. [Domain Model — Enums & Value Objects](#2-domain-model--enums--value-objects)
3. [Domain Rules & Business Logic](#3-domain-rules--business-logic)
4. [Service Interfaces (Application Abstractions)](#4-service-interfaces-application-abstractions)
5. [CQRS Handlers — Commands & Queries](#5-cqrs-handlers--commands--queries)
6. [Validators (FluentValidation)](#6-validators-fluentvalidation)
7. [DTOs (Request/Response)](#7-dtos-requestresponse)

---

## 1. Domain Model — Entities

### 1.1 CreditAssessment

**File:** `VelocityCredit.Domain/Entities/CreditAssessment.cs`

Stores the result of an AI credit scoring prediction for a specific loan application.

```
CreditAssessment
├── Id: Guid (PK)
├── BorrowerId: Guid (FK → Borrower)
├── LoanApplicationId: Guid? (FK → LoanApplication, nullable — can be standalone)
├── LoanProductId: Guid? (FK → LoanProduct)
│
├── ── Scoring Inputs ──
├── RequestedAmount: decimal
├── RequestedTenureMonths: int
├── ProposedEmi: decimal
│
├── ── Model Output ──
├── DefaultProbability: decimal (0.0–1.0, precision 18,6)
├── VelocityScore: int (0–1000, derived: (1 - DefaultProbability) × 1000)
├── RiskLevel: RiskLevel (enum: Low, Medium, High, VeryHigh)
│
├── ── Explanations ──
├── RiskFactors: string (JSON array of top risk factor descriptions)
├── ImprovementSuggestions: string (JSON array of suggestions)
├── FeatureImportance: string (JSON dict: feature_name → SHAP value)
├── ApprovalProbability: decimal? (business-rule-derived, nullable)
│
├── ── Model Metadata ──
├── ModelVersion: string (e.g., "credit_scoring_v1")
├── ModelName: string (e.g., "LightGBM Binary Classifier")
│
├── ── Audit ──
├── AssessedAt: DateTimeOffset
├── AssessedBySystem: bool (true = AI, false = manual override)
├── OverriddenByAdminId: Guid? (if admin manually overrode)
├── OverrideReason: string? (required when overridden)
│
└── Navigation Properties
    ├── Borrower → Borrower
    ├── LoanApplication → LoanApplication?
    └── LoanProduct → LoanProduct?
```

**Business Rules:**
- `VelocityScore` MUST equal `(int)((1 - DefaultProbability) × 1000)` — never set independently
- `RiskLevel` MUST be derived from `DefaultProbability` using configurable thresholds (see §3.1)
- `FeatureImportance` stores SHAP values as JSON for audit trail — NEVER expose raw model internals to users
- One active `CreditAssessment` per `LoanApplication` — new assessment replaces old (soft-delete old, keep for audit)
- `OverriddenByAdminId` + `OverrideReason` are required together (both null or both set)
- `AssessedAt` uses `DateTimeOffset.UtcNow` — never local time

### 1.2 LoanRecommendation

**File:** `VelocityCredit.Domain/Entities/LoanRecommendation.cs`

Stores AI-generated loan product recommendations for a borrower.

```
LoanRecommendation
├── Id: Guid (PK)
├── BorrowerId: Guid (FK → Borrower)
│
├── ── Recommendations (stored as JSON array) ──
├── Recommendations: string (JSON array of RecommendationItem)
│     Each item:
│     ├── LoanProductId: Guid
│     ├── ProductCode: string (e.g., "PERSONAL")
│     ├── Probability: decimal (model's class probability)
│     ├── IsEligible: bool (business rule check passed)
│     ├── IneligibilityReason: string? (if not eligible)
│     └── Reasoning: string (SHAP-based explanation)
│
├── ── Model Metadata ──
├── ModelVersion: string
├── ModelName: string
│
├── ── Audit ──
├── GeneratedAt: DateTimeOffset
└── ExpiresAt: DateTimeOffset (recommendations valid for 24 hours)
```

**Business Rules:**
- Maximum 4 recommendations (one per product type)
- Sorted by probability descending
- Eligibility check filters products where borrower doesn't meet min CIBIL, min income, or max DTI
- Recommendations expire after 24 hours (borrower profile may change)
- Generate new recommendations when borrower profile is updated or on-demand

### 1.3 ChatConversation & ChatMessage

**File:** `VelocityCredit.Domain/Entities/ChatConversation.cs`

```
ChatConversation
├── Id: Guid (PK)
├── UserId: string (FK → ApplicationUser.Id)
├── Title: string (auto-generated from first message, max 100 chars)
├── StartedAt: DateTimeOffset
├── LastMessageAt: DateTimeOffset
├── MessageCount: int
├── Status: ConversationStatus (Active, Archived)
└── Messages: ICollection<ChatMessage>

ChatMessage
├── Id: Guid (PK)
├── ConversationId: Guid (FK → ChatConversation)
├── Role: ChatRole (User, Assistant, System)
├── Content: string (max 4000 chars for user, max 8000 for assistant)
├── ToolsUsed: string? (JSON array of tool names invoked)
├── TokensUsed: int? (for cost tracking)
├── SentAt: DateTimeOffset
└── Navigation: Conversation → ChatConversation
```

**Business Rules:**
- Conversations are user-scoped — a user can ONLY access their own conversations
- Maximum 100 messages per conversation (start new conversation after limit)
- Maximum 50 active conversations per user (oldest auto-archived)
- System messages are NEVER exposed to the API (internal orchestration only)
- `Content` is sanitized for XSS before storage (HTML-encode user input)
- `TokensUsed` tracked for cost monitoring — alert admin if monthly cost exceeds threshold

### 1.4 AnomalyAlert

**File:** `VelocityCredit.Domain/Entities/AnomalyAlert.cs`

```
AnomalyAlert
├── Id: Guid (PK)
├── BorrowerId: Guid (FK → Borrower)
├── TransactionRecordId: Guid? (FK → TransactionRecord, nullable for aggregate alerts)
│
├── ── Alert Details ──
├── AlertType: AnomalyAlertType (enum: SpendingAnomaly, UnusualAmount, UnusualTime, FrequencySpike, NewMerchantCategory)
├── Severity: AlertSeverity (enum: Low, Medium, High)
├── AnomalyScore: float (lower = more anomalous, from model)
├── Title: string (e.g., "Unusual transaction detected")
├── Description: string (human-readable explanation from SHAP)
├── ShapExplanation: string (JSON dict: feature → contribution value)
│
├── ── Status ──
├── Status: AlertStatus (enum: New, Viewed, Dismissed, Investigated)
├── DismissedAt: DateTimeOffset?
├── DismissedByUserId: string?
├── DismissalReason: string?
│
├── ── Audit ──
├── DetectedAt: DateTimeOffset
├── ModelVersion: string
│
└── Navigation Properties
    ├── Borrower → Borrower
    └── TransactionRecord → TransactionRecord?
```

**Business Rules:**
- Alerts are generated automatically when anomaly detection runs on a borrower's transactions
- `Severity` is derived from `AnomalyScore`: < -0.5 → High, < 0.0 → Medium, else Low
- Users can dismiss alerts (requires `DismissalReason`)
- Dismissed alerts are hidden from the dashboard but retained for audit
- Maximum 100 active (non-dismissed) alerts per borrower
- Alerts older than 90 days are auto-archived (not deleted)

### 1.5 FinancialHealthAssessment

**File:** `VelocityCredit.Domain/Entities/FinancialHealthAssessment.cs`

```
FinancialHealthAssessment
├── Id: Guid (PK)
├── BorrowerId: Guid (FK → Borrower)
├── FinancialStatementId: Guid? (FK → FinancialStatement, if triggered by statement analysis)
│
├── ── Model Output ──
├── HealthCategory: HealthCategory (enum: Healthy, AtRisk, Critical)
├── HealthScore: int (0–100)
├── DefaultProbability: decimal (0.0–1.0, calibrated P(delinquent) from ONNX)
│   // HealthCategory and HealthScore are derived from DefaultProbability via
│   // configurable thresholds: Healthy < 0.10, AtRisk [0.10, 0.50), Critical ≥ 0.50
│
├── ── Explanations ──
├── Recommendations: string (JSON array of actionable recommendation strings)
├── TopRiskFactors: string (JSON array of feature-contribution pairs)
├── ShapValues: string (JSON dict: feature_name → SHAP value)
│
├── ── Model Metadata ──
├── ModelVersion: string
├── ThresholdsUsed: string (JSON: {HealthyMax: 0.10, AtRiskMax: 0.50})
│
├── ── Audit ──
├── AssessedAt: DateTimeOffset
│
└── Navigation Properties
    ├── Borrower → Borrower
    └── FinancialStatement → FinancialStatement?
```

**Business Rules:**
- `HealthScore` = `(int)((1 - DefaultProbability) × 100)`
- `HealthCategory` derived from `DefaultProbability` using configurable thresholds:
  - `< HealthyMax (default 0.10)` → Healthy
  - `< AtRiskMax (default 0.50)` → AtRisk
  - `≥ AtRiskMax` → Critical
- `Recommendations` generated by a rules engine based on `HealthCategory` and feature values
- One assessment per `FinancialStatement` — regenerate when statement is updated
- Store `ThresholdsUsed` for audit trail (thresholds may change over time)

---

## 2. Domain Model — Enums & Value Objects

### 2.1 Enums

**File:** `VelocityCredit.Domain/Enums/` (new AI-specific enums)

```csharp
// RiskLevel.cs
public enum RiskLevel
{
    Low = 0,       // P(default) < 0.15
    Medium = 1,    // P(default) < 0.35
    High = 2,      // P(default) < 0.60
    VeryHigh = 3   // P(default) ≥ 0.60
}

// HealthCategory.cs
public enum HealthCategory
{
    Healthy = 0,   // P(delinquent) < 0.10
    AtRisk = 1,    // P(delinquent) < 0.50
    Critical = 2   // P(delinquent) ≥ 0.50
}

// AnomalyAlertType.cs
public enum AnomalyAlertType
{
    SpendingAnomaly = 0,      // General spending pattern anomaly
    UnusualAmount = 1,         // Transaction amount significantly different from norm
    UnusualTime = 2,           // Transaction at atypical time (night, etc.)
    FrequencySpike = 3,        // Unusually high transaction frequency
    NewMerchantCategory = 4    // Spending in previously unseen category
}

// AlertSeverity.cs
public enum AlertSeverity
{
    Low = 0,       // AnomalyScore >= 0.0 (borderline)
    Medium = 1,    // AnomalyScore < 0.0 (notable)
    High = 2       // AnomalyScore < -0.5 (significant)
}

// AlertStatus.cs
public enum AlertStatus
{
    New = 0,
    Viewed = 1,
    Dismissed = 2,
    Investigated = 3   // Admin-escalated
}

// ConversationStatus.cs
public enum ConversationStatus
{
    Active = 0,
    Archived = 1
}

// ChatRole.cs
public enum ChatRole
{
    User = 0,
    Assistant = 1,
    System = 2    // Internal only — never exposed to API
}
```

### 2.2 Value Objects

```csharp
// CreditScoringFeatures.cs — Input to the credit scoring model (14 features)
// Must provide ALL raw data needed by the feature mapper to produce float[14]
public record CreditScoringFeatures(
    // ── Income & Employment (maps to Borrower fields) ──
    decimal MonthlyIncome,           // INR, from Borrower.MonthlyIncome → log1p(income)
    int EmploymentTenureYears,       // Years at current employer → employment_stability band (0–4)
    decimal DtiRatio,                // (ExistingEmi + ProposedEmi) / MonthlyIncome → estimated_dti
    int Age,                         // Borrower age → age_band (0–4)
    bool HasExistingEmi,             // Any active EMIs → 1/0

    // ── Delinquency History (from CIBIL bureau report) ──
    int TimesPastDue30,              // 30-day DPD count
    int TimesPastDue60,              // 60-day DPD count
    int TimesDelinquent,             // Total delinquency count
    // Derived: total_delinquencies = sum(30 + 60 + delinquent)
    // Derived: has_delinquency = total_delinquencies > 0 ? 1 : 0

    // ── Trade Line Features (from CIBIL bureau report) ──
    int ActiveTradeLines,            // Tot_Active_TL → active_ratio
    int TotalTradeLines,             // Total_TL → denominator for active_ratio
    int UnsecuredTradeLines,         // Unsecured_TL → unsecured_ratio
    int SecuredTradeLines,           // Secured_TL → denominator for unsecured_ratio
    int CreditProductTypeCount,      // Count of non-zero TL types (CC, PL, Home, Gold, Auto, Consumer) → credit_mix_count

    // ── Inquiry Activity ──
    int TotalEnquiries,              // tot_enq → log1p(enquiries)

    // ── Demographics (encoded) ──
    int EducationLevel,              // SSC=0, 12TH=1, GRADUATE=2, POST-GRAD=3, PROFESSIONAL=4
    int MaritalStatus,               // Single=0, Married=1
    int Gender                       // M=0, F=1
);

// TransactionFeatures.cs — Input to the anomaly detection model
// Provides application-level transaction data; FeatureMapper converts to float[16]
public record TransactionFeatures(
    decimal Amount,
    float AmountZScore,          // Z-score relative to borrower's average
    int Hour,                    // 0–23
    int DayOfWeek,               // 0–6
    bool IsNight,                // hour >= 22 OR hour <= 5
    int TransactionCount24h,     // # transactions in last 24 hours
    int ChannelEncoded,          // Payment channel as int (UPI=0, NEFT=1, IMPS=2, RTGS=3, Card=4)
    int DaysSinceFirstTransaction // Days since borrower's first transaction (from registration date)
);

// FinancialHealthFeatures.cs — Input to the financial health model (13 features)
// Provides raw data; FeatureMapper applies clipping, log transforms, and derived features
public record FinancialHealthFeatures(
    float CreditUtilization,       // 0–1.5 (revolving utilization) → clipped in mapper
    int Age,                        // Borrower age
    float DebtToIncomeRatio,        // 0–3.0 → clipped in mapper
    float MonthlyIncome,            // Raw monthly income (₹) → used for imputation AND log transform
    int OpenCreditLines,            // Active credit accounts
    int RealEstateLoans,            // Property loans
    int Dependents,                 // Financial dependents
    int PastDue30_59,               // 30–59 day DPD count → clipped [0, 20]
    int PastDue60_89,               // 60–89 day DPD count → clipped [0, 20]
    int PastDue90Plus               // 90+ day DPD count → clipped [0, 20]
    // Derived by mapper: MonthlyIncomeLog = log1p(MonthlyIncome)
    // Derived by mapper: TotalPastDue = PastDue30_59 + PastDue60_89 + PastDue90Plus
    // Derived by mapper: HasPastDue = TotalPastDue > 0 ? 1 : 0
);
```

---

## 3. Domain Rules & Business Logic

### 3.1 Credit Score Threshold Configuration

Thresholds MUST be configurable (not hard-coded) via `appsettings.json`:

```json
{
  "AI": {
    "CreditScoring": {
      "ModelPath": "AI/Models/credit_scoring_v1.onnx",
      "RiskThresholds": {
        "Low": 0.15,
        "Medium": 0.35,
        "High": 0.60
      }
    },
    "FinancialHealth": {
      "ModelPath": "AI/Models/financial_health_v3_rf_processed_input.onnx",
      "HealthyThreshold": 0.10,
      "AtRiskThreshold": 0.50
    },
    "AnomalyDetection": {
      "ModelPath": "AI/Models/anomaly_detection_v1.onnx",
      "AnomalyScoreThreshold": -0.5,
      "MaxAlertsPerBorrower": 100
    },
    "LoanRecommendation": {
      "ModelPath": "AI/Models/loan_recommendation_v1.onnx",
      "RecommendationExpiryHours": 24,
      "MinProbabilityThreshold": 0.05
    },
    "Chatbot": {
      "Provider": "OpenAI",
      "ModelId": "gpt-5.4-nano",
      "MaxTokens": 1024,
      "Temperature": 0.3,
      "MaxMessagesPerConversation": 100,
      "MaxConversationsPerUser": 50
    }
  }
}
```

### 3.2 Risk Factor Generation Rules

After the credit scoring model produces `DefaultProbability` and SHAP values, generate human-readable risk factors:

| SHAP Feature | Condition | Risk Factor Text |
|---|---|---|
| `total_delinquencies` | High positive SHAP | "History of late payments detected ({count} past-due events)" |
| `estimated_dti` | High positive SHAP AND DTI > 0.5 | "High debt-to-income ratio ({ratio:P0}) — EMI obligations exceed 50% of income" |
| `log_monthly_income` | Low value AND negative SHAP | "Monthly income (₹{income:N0}) is below the typical range for this loan amount" |
| `has_delinquency` | SHAP > 0 | "Previous delinquency history is a risk signal" |
| `active_ratio` | High SHAP AND many active TLs | "Large number of active credit lines ({count}) increases default risk" |
| `credit_mix_count` | Low value | "Limited credit history diversity (only {count} credit types)" |

### 3.3 Improvement Suggestion Generation Rules

| Condition | Suggestion |
|---|---|
| DTI > 0.5 | "Reduce monthly EMI obligations by ₹{excess:N0} to bring DTI below 50%" |
| Low income relative to loan | "Consider a smaller loan amount (₹{suggested:N0}) to improve approval odds" |
| Has delinquency | "Maintain on-time payments for 6+ months to improve your profile" |
| Low credit mix | "Consider diversifying credit types (e.g., credit card if only loans exist)" |
| High utilization | "Reduce credit card utilization below 30% of your limit" |
| Short employment tenure | "Your current employment tenure is short — longer tenure improves creditworthiness" |

### 3.4 Financial Health Recommendation Engine

Based on classified health category AND feature values:

**Critical Category:**
- "⚠️ Your spending exceeds your income. Consider reducing discretionary expenses."
- "Consider consolidating existing EMIs into a single lower-interest loan."
- "Set up automatic savings of at least 10% of your monthly income."
- If DTI > 0.6: "Your EMI burden is very high. Consider restructuring existing loans."
- If past_due > 0: "Clear overdue payments immediately to stop CIBIL score damage."

**AtRisk Category:**
- "Your savings rate is below recommended levels. Aim for 20% of monthly income."
- "Review your subscription services — cancel unused ones."
- "Maintain your CIBIL score by ensuring all EMIs are paid on time."
- If utilization > 0.5: "Reduce credit card utilization to below 30%."

**Healthy Category:**
- "✅ Great financial health! Consider investing surplus savings."
- "You may qualify for premium loan products with better interest rates."
- "Consider building an emergency fund of 6 months' expenses."

---

## 4. Service Interfaces (Application Abstractions)

All AI service interfaces reside in `VelocityCredit.Application/Abstractions/AI/`.

### 4.1 ICreditScoringService

```csharp
public interface ICreditScoringService
{
    /// <summary>
    /// Predict the probability of loan default for a borrower.
    /// Returns default probability, risk category, and feature importance.
    /// </summary>
    Task<CreditScoreResult> PredictDefaultProbabilityAsync(
        CreditScoringFeatures features,
        CancellationToken cancellationToken = default);
}

public record CreditScoreResult(
    decimal DefaultProbability,    // 0.0–1.0
    string RiskCategory,           // "Low", "Medium", "High", "VeryHigh"
    Dictionary<string, float> FeatureImportance  // SHAP values
);
```

### 4.2 ILoanRecommendationService

```csharp
public interface ILoanRecommendationService
{
    /// <summary>
    /// Generate loan product recommendations based on borrower profile.
    /// Returns per-product probabilities sorted by likelihood.
    /// </summary>
    Task<LoanRecommendationResult> RecommendAsync(
        LoanRecommendationFeatures features,
        CancellationToken cancellationToken = default);
}

public record LoanRecommendationFeatures(
    float CibilNormalized,      // CibilScore / 900
    float LogIncome,            // log1p(MonthlyIncome)
    float DtiRatio,             // 0–1
    int EmploymentType,         // 0–5
    float LoanToIncome,         // RequestedAmount / (MonthlyIncome × 12)
    float InterestRate,         // Product interest rate (10–24%)
    float GradeEncoded,         // Credit grade proxy (0–6)
    int HasExistingDebt         // 0 or 1
);

public record LoanRecommendationResult(
    List<ProductRecommendation> Recommendations   // Sorted by probability desc
);

public record ProductRecommendation(
    int ProductType,           // 0=Personal, 1=Business, 2=Education, 3=Emergency
    float Probability,         // Model's class probability
    string ProductName         // Human-readable name
);
```

### 4.3 IAnomalyDetectionService

```csharp
public interface IAnomalyDetectionService
{
    /// <summary>
    /// Detect spending anomalies in a borrower's recent transactions.
    /// Returns anomaly scores and explanations for each transaction.
    /// </summary>
    Task<AnomalyDetectionResult> DetectAnomaliesAsync(
        List<TransactionFeatures> transactions,
        CancellationToken cancellationToken = default);
}

public record AnomalyDetectionResult(
    List<TransactionAnomaly> Anomalies,
    int TotalTransactionsAnalyzed,
    float AnomalyRate                // Percentage of anomalous transactions
);

public record TransactionAnomaly(
    Guid TransactionId,
    float AnomalyScore,              // Lower = more anomalous
    bool IsAnomaly,                  // score < threshold
    string Reason                    // Human-readable SHAP explanation
);
```

### 4.4 IFinancialHealthService

```csharp
public interface IFinancialHealthService
{
    /// <summary>
    /// Classify a borrower's financial health based on credit bureau data.
    /// Returns health category, score, and recommendations.
    /// </summary>
    Task<FinancialHealthResult> ClassifyHealthAsync(
        FinancialHealthFeatures features,
        CancellationToken cancellationToken = default);
}

public record FinancialHealthResult(
    string Category,                 // "Healthy", "AtRisk", "Critical"
    int HealthScore,                 // 0–100, computed as (int)(100 * (1 - DelinquencyProbability))
    float DelinquencyProbability,    // Raw P(delinquent) from ONNX [0.0–1.0]
    List<string> Recommendations     // Actionable insights
);
// Category is derived from DelinquencyProbability via configurable thresholds:
//   Healthy:  P(delinquent) < 0.10
//   AtRisk:   0.10 <= P(delinquent) < 0.50
//   Critical: P(delinquent) >= 0.50
```

### 4.5 IChatbotService

```csharp
public interface IChatbotService
{
    /// <summary>
    /// Send a message to the AI chatbot and receive a response.
    /// Supports function calling via Semantic Kernel plugins.
    /// </summary>
    Task<ChatResponse> ChatAsync(
        string userId,
        string message,
        List<ChatMessageDto>? history = null,
        CancellationToken cancellationToken = default);
}

public record ChatResponse(
    string Message,
    List<string> ToolsUsed  // Names of Semantic Kernel functions invoked
);

public record ChatMessageDto(
    string Role,    // "user" or "assistant"
    string Content
);
```

---

## 5. CQRS Handlers — Commands & Queries

All handlers reside in `VelocityCredit.Application/AI/`. Follow existing patterns from `Lending/` and `Payments/`.

### 5.1 Credit Scoring

#### GetCreditScoreQuery

- **File:** `AI/Queries/GetCreditScore/GetCreditScoreQuery.cs`
- **Input:** `BorrowerId`, `LoanProductId`, `LoanAmount`, `TenureMonths`, `ProposedEmi`
- **Action:**
  1. Load `Borrower` by ID — fail if not found
  2. Validate `Borrower.CibilScore` is available — fail if null (bureau check not done)
  3. Load `LoanProduct` by ID
  4. Build `CreditScoringFeatures` from Borrower + LoanProduct + request params
  5. Call `ICreditScoringService.PredictDefaultProbabilityAsync()`
  6. Create `CreditAssessment` entity with results
  7. Persist via `IUnitOfWork`
- **Returns:** `Result<CreditScoreResponseDto>` containing `VelocityScore`, `RiskLevel`, `RiskFactors`, `Suggestions`, `ApprovalProbability`
- **Authorization:** Authenticated user (own profile) or Admin
- **Corner Cases:**
  - If `CibilScore` is null, return specific error: "CIBIL score is not available. Please complete bureau check first."
  - If `MonthlyIncome` is 0, set DTI to max (1.0) — don't divide by zero
  - If ONNX model file is missing at startup, service throws `FileNotFoundException` — caught by global error handler, returns 503 Service Unavailable
  - If a previous `CreditAssessment` exists for the same `LoanApplicationId`, soft-delete it (set `IsDeleted = true`) before creating new one

#### GetCreditAssessmentQuery

- **File:** `AI/Queries/GetCreditAssessment/GetCreditAssessmentQuery.cs`
- **Input:** `BorrowerId` or `LoanApplicationId`
- **Action:** Load most recent non-deleted `CreditAssessment`
- **Returns:** `Result<CreditAssessmentDto>` — returns null result if none exists (not an error)
- **Authorization:** Borrower (own) or Admin

### 5.2 Loan Recommendations

#### GetLoanRecommendationsQuery

- **File:** `AI/Queries/GetLoanRecommendations/GetLoanRecommendationsQuery.cs`
- **Input:** `BorrowerId`
- **Action:**
  1. Check if a non-expired `LoanRecommendation` exists (< 24 hours old)
  2. If exists and still valid, return cached recommendations
  3. If not, load `Borrower`, build `LoanRecommendationFeatures`
  4. Call `ILoanRecommendationService.RecommendAsync()`
  5. For each recommendation, check eligibility against `LoanProduct` rules (min CIBIL, min income, max DTI)
  6. Create/update `LoanRecommendation` entity
  7. Persist and return
- **Returns:** `Result<LoanRecommendationResponseDto>` with sorted list of product recommendations
- **Authorization:** Authenticated user (own profile)
- **Corner Cases:**
  - If no loan products are configured in DB, return empty recommendations with message
  - If borrower has no CIBIL score, skip CIBIL-dependent eligibility checks (mark as "CIBIL check pending")
  - Recommendation caching (24h expiry) prevents unnecessary model inference on page refresh

### 5.3 AI Chatbot

#### SendChatMessageQuery

- **File:** `AI/Queries/SendChatMessage/SendChatMessageQuery.cs`
- **Input:** `UserId`, `Message`, `ConversationId?`, `ConversationHistory?`
- **Action:**
  1. If `ConversationId` provided, load conversation and validate ownership
  2. If new conversation (no ID), create `ChatConversation` entity
  3. Validate message length (max 4000 chars)
  4. Check conversation message limit (max 100)
  5. Call `IChatbotService.ChatAsync()` with message + history
  6. Persist user message + assistant response as `ChatMessage` entities
  7. Update `ChatConversation.LastMessageAt` and `MessageCount`
- **Returns:** `Result<ChatResponseDto>` with assistant's response and tools used
- **Authorization:** Authenticated user
- **Corner Cases:**
  - If LLM API is unavailable (network error, rate limit), return friendly fallback: "I'm temporarily unavailable. Please try again in a moment, or contact support@velocitycredit.com."
  - If message contains potential PII (Aadhaar regex pattern `[2-9]{1}[0-9]{11}`), sanitize before sending to LLM
  - If OpenAI API key is not configured, return: "AI chatbot is not configured. Please contact your administrator."
  - Rate limit: 10 messages per minute per user

#### GetChatConversationsQuery

- **File:** `AI/Queries/GetChatConversations/GetChatConversationsQuery.cs`
- **Input:** `UserId`, pagination params
- **Returns:** Paginated list of `ChatConversationDto` (id, title, lastMessageAt, messageCount)

#### GetChatMessagesQuery

- **File:** `AI/Queries/GetChatMessages/GetChatMessagesQuery.cs`
- **Input:** `UserId`, `ConversationId`, pagination params
- **Returns:** Paginated list of `ChatMessageDto` — excludes System role messages

### 5.4 Anomaly Detection

#### DetectAnomaliesCommand

- **File:** `AI/Commands/DetectAnomalies/DetectAnomaliesCommand.cs`
- **Input:** `BorrowerId`, `TransactionLogId?` (specific log) or all recent transactions
- **Action:**
  1. Load borrower's `TransactionRecord` entries (from Phase 3 Log Analyzer)
  2. Convert to `TransactionFeatures` list (compute Z-scores, encode categories)
  3. Call `IAnomalyDetectionService.DetectAnomaliesAsync()`
  4. For each detected anomaly, create `AnomalyAlert` entity with SHAP-derived explanation
  5. Check against max alerts per borrower limit
  6. Persist via `IUnitOfWork`
- **Returns:** `Result<AnomalyDetectionResponseDto>` with alert count and summary
- **Authorization:** System (background job) or Admin
- **Corner Cases:**
  - If borrower has fewer than 10 transactions, skip anomaly detection (insufficient data) — return message
  - If model returns no anomalies, still log the "clean" analysis for audit
  - Z-score computation requires at least 5 transactions in the same category — use global Z-score otherwise

#### GetAnomalyAlertsQuery

- **File:** `AI/Queries/GetAnomalyAlerts/GetAnomalyAlertsQuery.cs`
- **Input:** `BorrowerId`, `Status?` filter, pagination params
- **Returns:** Paginated list of `AnomalyAlertDto` with details and SHAP explanations

#### DismissAnomalyAlertCommand

- **File:** `AI/Commands/DismissAnomalyAlert/DismissAnomalyAlertCommand.cs`
- **Input:** `AlertId`, `DismissalReason`
- **Action:** Update `AnomalyAlert.Status` → Dismissed, set `DismissedAt`, `DismissedByUserId`, `DismissalReason`
- **Returns:** `Result<Unit>`
- **Validation:** `DismissalReason` is required, min 10 characters

### 5.5 Financial Health

#### GetFinancialHealthQuery

- **File:** `AI/Queries/GetFinancialHealth/GetFinancialHealthQuery.cs`
- **Input:** `BorrowerId`
- **Action:**
  1. Check if a recent `FinancialHealthAssessment` exists (< 7 days old, linked to latest statement)
  2. If valid cached assessment exists, return it
  3. Otherwise, load borrower profile + latest `FinancialStatement` (from Phase 3)
  4. Build `FinancialHealthFeatures` from borrower + statement data
  5. Call `IFinancialHealthService.ClassifyHealthAsync()`
  6. Generate recommendations using rules engine
  7. Create `FinancialHealthAssessment` entity
  8. Persist and return
- **Returns:** `Result<FinancialHealthResponseDto>` with health score, category, probabilities, recommendations
- **Authorization:** Authenticated user (own profile) or Admin
- **Corner Cases:**
  - If no `FinancialStatement` exists for borrower, return error: "Upload a bank statement first to get your financial health assessment."
  - If borrower has no credit bureau data (no past-due counts), set past-due features to 0
  - Assessment caching (7 days) prevents unnecessary inference — regenerate when new statement is uploaded

---

## 6. Validators (FluentValidation)

### 6.1 GetCreditScoreQueryValidator

```
Rules:
- BorrowerId: NotEmpty
- LoanProductId: NotEmpty
- LoanAmount: GreaterThan(0), LessThanOrEqualTo(50,00,000)
- TenureMonths: InclusiveBetween(3, 84)   // 3 months to 7 years
- ProposedEmi: GreaterThan(0)
```

### 6.2 SendChatMessageQueryValidator

```
Rules:
- UserId: NotEmpty
- Message: NotEmpty, MaxLength(4000)
- Message: Must not contain Aadhaar-like patterns (regex: [2-9]\d{11})
- ConversationHistory: MaxCount(100) if provided
```

### 6.3 DetectAnomaliesCommandValidator

```
Rules:
- BorrowerId: NotEmpty
- TransactionLogId: If provided, must be a valid GUID
```

### 6.4 DismissAnomalyAlertCommandValidator

```
Rules:
- AlertId: NotEmpty
- DismissalReason: NotEmpty, MinLength(10), MaxLength(500)
```

### 6.5 GetFinancialHealthQueryValidator

```
Rules:
- BorrowerId: NotEmpty
```

---

## 7. DTOs (Request/Response)

### 7.1 Credit Scoring DTOs

```
GetCreditScoreRequest {
    BorrowerId: Guid
    LoanProductId: Guid
    LoanAmount: decimal
    TenureMonths: int
    ProposedEmi: decimal
}

CreditScoreResponseDto {
    AssessmentId: Guid
    VelocityScore: int               // 0–1000
    RiskLevel: string                 // "Low", "Medium", "High", "VeryHigh"
    DefaultProbability: decimal       // 0.0–1.0 (admin only — hidden from borrower)
    RiskFactors: List<string>         // Human-readable risk factors
    ImprovementSuggestions: List<string>
    ApprovalProbability: decimal?     // Percentage (if derivable)
    ModelVersion: string
    AssessedAt: DateTimeOffset
}
```

### 7.2 Loan Recommendation DTOs

```
LoanRecommendationResponseDto {
    BorrowerId: Guid
    Recommendations: List<RecommendationItemDto>
    GeneratedAt: DateTimeOffset
    ExpiresAt: DateTimeOffset
}

RecommendationItemDto {
    LoanProductId: Guid
    ProductCode: string
    ProductName: string
    Probability: decimal              // Model's class probability
    IsEligible: bool
    IneligibilityReason: string?      // If not eligible
    Reasoning: string                 // SHAP-based explanation
    MinAmount: decimal                // Product's minimum loan amount
    MaxAmount: decimal                // Product's maximum loan amount
    InterestRateRange: string         // e.g., "10%–18%"
}
```

### 7.3 Chatbot DTOs

```
ChatRequest {
    Message: string
    ConversationId: Guid?             // Null for new conversation
    History: List<ChatMessageDto>?    // Optional client-managed history
}

ChatResponseDto {
    ConversationId: Guid
    Message: string
    ToolsUsed: List<string>
    Timestamp: DateTimeOffset
}

ChatConversationDto {
    Id: Guid
    Title: string
    StartedAt: DateTimeOffset
    LastMessageAt: DateTimeOffset
    MessageCount: int
}
```

### 7.4 Anomaly Detection DTOs

```
AnomalyDetectionResponseDto {
    BorrowerId: Guid
    TotalTransactionsAnalyzed: int
    AnomaliesDetected: int
    AnomalyRate: float
    Alerts: List<AnomalyAlertDto>
}

AnomalyAlertDto {
    Id: Guid
    AlertType: string
    Severity: string
    Title: string
    Description: string
    AnomalyScore: float
    TransactionRecordId: Guid?
    TransactionDate: DateTimeOffset?
    TransactionAmount: decimal?
    Status: string
    DetectedAt: DateTimeOffset
}

DismissAnomalyAlertRequest {
    DismissalReason: string
}
```

### 7.5 Financial Health DTOs

```
FinancialHealthResponseDto {
    BorrowerId: Guid
    HealthCategory: string            // "Healthy", "AtRisk", "Critical" (derived from DelinquencyProbability)
    HealthScore: int                  // 0–100, computed as (int)(100 * (1 - DelinquencyProbability))
    DelinquencyProbability: float     // Raw P(delinquent) from ONNX binary classifier [0.0–1.0]
    Recommendations: List<string>
    TopRiskFactors: List<RiskFactorDto>
    SavingsRate: decimal?             // From FinancialStatement (if available)
    DtiRatio: decimal?
    AssessedAt: DateTimeOffset
    ModelVersion: string
    ThresholdsUsed: ThresholdsDto     // The thresholds used for category derivation
}

ThresholdsDto {
    HealthyMax: float                 // Default: 0.10 — P(delinquent) < this → Healthy
    AtRiskMax: float                  // Default: 0.50 — P(delinquent) < this → AtRisk, else Critical
}

RiskFactorDto {
    Feature: string                   // Friendly name
    Contribution: float               // SHAP value (positive = increases risk)
    Description: string               // Human-readable
}
```

---

## Next Document

Continue to [03-INFRASTRUCTURE_AND_INTEGRATION.md](03-INFRASTRUCTURE_AND_INTEGRATION.md) for ONNX Runtime integration, Semantic Kernel chatbot implementation, DI registration, configuration, and feature mapper specifications.
