# GAP 03 — AI-Based Analysis for Loan Decisions

> **Priority:** 🟡 High — ONNX services work, but outputs are not used in the lending workflow  
> **Requirement:** "Include AI-based analysis for better loan decisions"  
> **Current Status:** All four ONNX models are deployed, inference services are functional and tested. The gap is twofold: (1) some feature vectors use hardcoded placeholder values, and (2) AI outputs are computed but never wired into the loan approval/rejection decision flow.

---

## 0. The 4 AI Models — Beginner-Friendly Overview

Velocity Credit uses **4 machine learning models** (stored as `.onnx` files) that each answer a different question about a borrower. Think of them as specialized "calculators" that take in numbers about a person's finances and produce a prediction.

### 🔢 Model 1: Credit Scoring (`credit_scoring_v1.onnx`)

**What it answers:** _"How likely is this person to default (not pay back) a loan?"_

**Algorithm:** LightGBM binary classifier — it outputs a probability between 0% and 100%.

**When it's used:** When a borrower applies for a loan and the admin (or system) wants to assess risk before approving.

**Example:**
> Priya applies for a ₹5,00,000 personal loan. The system feeds her monthly income (₹75,000), age (28), existing EMI (₹8,000), and CIBIL score (720) into the model. It predicts **P(default) = 8%** → "Low Risk" → VelocityScore = 742. The admin sees this score on the application detail page and feels confident approving.

**API endpoint:** `POST /api/v1/ai/credit-score`

---

### 🏦 Model 2: Loan Recommendation (`loan_recommendation_v1.onnx`)

**What it answers:** _"Which type of loan product best fits this borrower?"_

**Algorithm:** XGBoost multi-class classifier — it picks between 4 product types: **Personal**, **Business**, **Education**, **Emergency**.

**When it's used:** After a borrower creates their profile, the system suggests which loan products they should consider (like "Recommended for You" on a shopping site).

**Example:**
> Rahul is a 35-year-old business owner earning ₹1,20,000/month with ₹15,000 existing EMI. The model outputs probabilities: Personal (22%), **Business (58%)**, Education (12%), Emergency (8%). The system recommends a Business Loan as the top match.

**API endpoint:** `GET /api/v1/ai/recommendations/{borrowerId}`

---

### 🚨 Model 3: Anomaly Detection (`anomaly_detection_v1.onnx`)

**What it answers:** _"Are any of this person's bank transactions suspicious or unusual?"_

**Algorithm:** XGBoost binary classifier with Isolation Forest scoring — it flags transactions that look "abnormal" compared to the person's typical pattern.

**When it's used:** After a borrower uploads their bank statement (CSV), the system scans every transaction to find outliers — unusually large amounts, odd timing, or patterns that might indicate fraud or financial stress.

**Example:**
> Meera uploads her 6-month HDFC statement. Most transactions are ₹500–₹5,000. The model flags a ₹2,50,000 debit on a Saturday as **"High severity anomaly"** (amount z-score = 4.2, unusual day). The admin reviews this before approving her loan.

**API endpoints:**
- Admin triggers detection: `POST /api/v1/admin/ai/anomalies/run`
- Borrower views alerts: `GET /api/v1/ai/anomalies/{borrowerId}`

---

### 💚 Model 4: Financial Health (`financial_health_v3_rf_processed_input.onnx`)

**What it answers:** _"Overall, is this person's financial situation Healthy, At-Risk, or Critical?"_

**Algorithm:** Random Forest binary classifier with 3-class mapping — takes 13 preprocessed features (income, expenses, savings rate, debt ratios, etc.) and classifies overall health.

**When it's used:** To give borrowers and admins a quick "traffic light" summary of financial wellbeing, independent of any specific loan application. Useful for financial literacy dashboards and proactive risk alerts.

**Example:**
> Arjun earns ₹50,000/month, spends ₹42,000, has ₹5,000 EMI, and only ₹3,000 savings. The model classifies him as **"At-Risk"** (savings rate 6%, DTI ratio high). The system suggests: "Consider reducing discretionary spending before taking on new debt."

**API endpoint:** `GET /api/v1/ai/financial-health/{borrowerId}`

---

### How the Models Work Together (Target Flow)

```
Borrower uploads bank statement
    │
    ▼
Parse & Categorize transactions (Log Analyzer)
    │
    ▼
Generate Financial Statement (income, expenses, savings)
    │
    ├──► Model 3: Anomaly Detection (flag suspicious transactions)
    ├──► Model 4: Financial Health (classify overall health)
    │
    ▼
Borrower applies for a loan
    │
    ├──► Model 1: Credit Scoring (predict default probability)
    └──► Model 2: Loan Recommendation (suggest best product)
    │
    ▼
Admin reviews application with AI insights visible
```

> **Current gap:** The models produce predictions, but the results are not yet wired into the loan approval workflow. See [§2.3 — AI Scores Not Wired into Loan Approval Flow](#23--ai-scores-not-wired-into-loan-approval-flow) below for details.

---

## 1. What Is Already Built

### 1.1 ONNX Model Services — ✅ All Functional

| Service | File | Model File | What It Does |
|---------|------|-----------|--------------|
| `OnnxCreditScoringService` | `src/VelocityCredit.Infrastructure/AI/Services/OnnxCreditScoringService.cs` | `credit_scoring_v1.onnx` | Predicts P(default) from 14 borrower features; LightGBM binary classifier |
| `OnnxLoanRecommendationService` | `src/VelocityCredit.Infrastructure/AI/Services/OnnxLoanRecommendationService.cs` | `loan_recommendation_v1.onnx` | Recommends loan products (Personal/Business/Education/Emergency) with per-class probabilities |
| `OnnxAnomalyDetectionService` | `src/VelocityCredit.Infrastructure/AI/Services/OnnxAnomalyDetectionService.cs` | `anomaly_detection_v1.onnx` | Flags suspicious transactions using Isolation Forest model |
| `OnnxFinancialHealthService` | `src/VelocityCredit.Infrastructure/AI/Services/OnnxFinancialHealthService.cs` | `financial_health_v3_rf_processed_input.onnx` | Classifies financial health (Healthy / At-Risk / Critical) |

### 1.2 Feature Mappers — ✅ All Implemented

| Mapper | File |
|--------|------|
| `CreditScoringFeatureMapper` | `src/VelocityCredit.Infrastructure/AI/FeatureMappers/CreditScoringFeatureMapper.cs` |
| `LoanRecommendationFeatureMapper` | `src/VelocityCredit.Infrastructure/AI/FeatureMappers/LoanRecommendationFeatureMapper.cs` |
| `AnomalyDetectionFeatureMapper` | `src/VelocityCredit.Infrastructure/AI/FeatureMappers/AnomalyDetectionFeatureMapper.cs` |
| `FinancialHealthFeatureMapper` | `src/VelocityCredit.Infrastructure/AI/FeatureMappers/FinancialHealthFeatureMapper.cs` |

### 1.3 Supporting Infrastructure — ✅ Complete

| Component | File | Purpose |
|-----------|------|---------|
| `FeatureVectorSanitizer` | `src/VelocityCredit.Infrastructure/AI/Services/FeatureVectorSanitizer.cs` | Replaces NaN/Infinity in ONNX inputs |
| `ModelIntegrityVerifier` | `src/VelocityCredit.Infrastructure/AI/Security/ModelIntegrityVerifier.cs` | SHA-256 hash verification of `.onnx` files against `model_registry.json` |
| `AiModelWarmupService` | `src/VelocityCredit.Infrastructure/AI/Services/AiModelWarmupService.cs` | Pre-warms ONNX sessions + verifies model integrity at startup |
| `AiModelHealthCheck` | `src/VelocityCredit.Infrastructure/HealthChecks/AiModelHealthCheck.cs` | Health check that verifies all 4 AI services are resolvable |
| `AiMetrics` | `src/VelocityCredit.Infrastructure/Telemetry/AiMetrics.cs` | OpenTelemetry counters/histograms for inference tracking |
| `model_registry.json` | `src/VelocityCredit.Infrastructure/AI/Models/model_registry.json` | Model metadata + expected SHA-256 hashes |

### 1.4 API Endpoints — ✅ Working

**Borrower-facing AI endpoints** (`src/VelocityCredit.Api/Controllers/AiController.cs`):

| Method | Endpoint | Handler |
|--------|----------|---------|
| `POST` | `/api/v1/ai/credit-score` | `GetCreditScoreQueryHandler` |
| `GET` | `/api/v1/ai/credit-score/{borrowerId}` | `GetCreditAssessmentByBorrowerQueryHandler` |
| `GET` | `/api/v1/ai/credit-score/application/{applicationId}` | `GetCreditAssessmentByApplicationQueryHandler` |
| `GET` | `/api/v1/ai/recommendations/{borrowerId}` | `GetLoanRecommendationsQueryHandler` |
| `GET` | `/api/v1/ai/anomalies/{borrowerId}` | `GetAnomalyAlertsQueryHandler` |
| `POST` | `/api/v1/ai/anomalies/{alertId}/dismiss` | `DismissAnomalyAlertCommandHandler` |
| `GET` | `/api/v1/ai/financial-health/{borrowerId}` | `GetFinancialHealthQueryHandler` |

**Admin-only AI endpoints** (`src/VelocityCredit.AdminApi/Controllers/AdminAiController.cs`):

| Method | Endpoint | Handler |
|--------|----------|---------|
| `GET` | `/api/v1/admin/ai/dashboard` | `GetAiDashboardQueryHandler` |
| `GET` | `/api/v1/admin/ai/credit-scores` | `GetAllCreditAssessmentsQueryHandler` |
| `GET` | `/api/v1/admin/ai/credit-scores/{id}` | `GetCreditAssessmentQueryHandler` |
| `PUT` | `/api/v1/admin/ai/credit-scores/{id}/override` | `OverrideCreditAssessmentCommandHandler` |
| `POST` | `/api/v1/admin/ai/anomalies/run` | `TriggerAnomalyDetectionCommandHandler` |

---

## 2. Gaps to Close

### 2.1 🔴 Credit Scoring Features Are Partially Hardcoded

**File:** `src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQueryHandler.cs`, lines 56-73

The `CreditScoringFeatures` value object requires 18 fields. Currently:

| Feature | Source | Status |
|---------|--------|--------|
| `MonthlyIncome` | `Borrower.MonthlyIncome` | ✅ Real |
| `DtiRatio` | Calculated `(ExistingEmi + ProposedEmi) / MonthlyIncome` | ✅ Real |
| `Age` | `Borrower.GetAge()` | ✅ Real |
| `HasExistingEmi` | `Borrower.ExistingEmiAmount > 0` | ✅ Real |
| `EmploymentTenureYears` | **Hardcoded: `0`** | ❌ Missing |
| `TimesPastDue30` | **Hardcoded: `0`** | ❌ Missing |
| `TimesPastDue60` | **Hardcoded: `0`** | ❌ Missing |
| `TimesDelinquent` | **Hardcoded: `0`** | ❌ Missing |
| `ActiveTradeLines` | **Hardcoded: `0`** | ❌ Missing |
| `TotalTradeLines` | **Hardcoded: `0`** | ❌ Missing |
| `UnsecuredTradeLines` | **Hardcoded: `0`** | ❌ Missing |
| `SecuredTradeLines` | **Hardcoded: `0`** | ❌ Missing |
| `CreditProductTypeCount` | **Hardcoded: `0`** | ❌ Missing |
| `TotalEnquiries` | **Hardcoded: `0`** | ❌ Missing |
| `EducationLevel` | **Hardcoded: `2` (Graduate)** | ❌ Missing |
| `MaritalStatus` | **Hardcoded: `0` (Single)** | ❌ Missing |
| `Gender` | **Hardcoded: `0` (Male)** | ❌ Missing |

**Impact:** The ONNX model receives mostly zero / default values for delinquency history, trade lines, and demographics. This means the model's predicted default probability is significantly less accurate than it should be.

**Root Cause:** The `Borrower` entity does not store credit bureau (CIBIL) report details. Fields like `TimesPastDue30`, `ActiveTradeLines`, etc., require either:
1. A CIBIL bureau report integration (not available).
2. New fields on the `Borrower` entity to capture this data during KYC / profile completion.
3. Deriving some values from the borrower's uploaded transaction history (e.g., delinquency indicators from missed EMI patterns).

**Recommended Approach:**
- **Short-term:** Add demographic fields (`EducationLevel`, `MaritalStatus`, `Gender`) to the `Borrower` entity or borrower profile form. These are easy to collect during registration.
- **Medium-term:** Add credit bureau fields (`TimesPastDue30/60`, `TimesDelinquent`, `ActiveTradeLines`, etc.) to a `CreditBureauReport` entity that gets populated when admin performs a bureau check.
- **Short-term workaround:** Derive partial features from transaction data — e.g., count of "EMI" category transactions as a proxy for `ActiveTradeLines`.

### 2.2 🔴 Anomaly Detection Features Partially Hardcoded

**File:** `src/VelocityCredit.Application/AI/Commands/DetectAnomalies/DetectAnomaliesCommandHandler.cs`, lines 131-159

| Feature | Source | Status |
|---------|--------|--------|
| `Amount` | `TransactionRecord.Amount` | ✅ Real |
| `AmountZScore` | Calculated from record set | ✅ Real |
| `DayOfWeek` | `TransactionDate.DayOfWeek` | ✅ Real |
| `DaysSinceFirstTransaction` | Calculated | ✅ Real |
| `TransactionCount24h` | Approximated (same-day count) | ⚠️ Approximate |
| `Hour` | **Hardcoded: `12`** | ❌ Missing |
| `IsNight` | **Hardcoded: `false`** | ❌ Missing |
| `ChannelEncoded` | **Hardcoded: `0` (UPI)** | ❌ Missing |

**Root Cause:** `TransactionRecord` stores date (`DateOnly`) but not time. Payment channel is not captured during CSV parsing.

**Recommended Approach:**
- If bank statements include timestamps, enhance `CsvTransactionParser` to extract `TransactionTime`.
- Add a `Channel` or `PaymentMode` field to `TransactionRecord` and derive it during parsing (e.g., descriptions containing "UPI", "NEFT", "IMPS", "RTGS", "ATM").
- Alternatively, accept the limitation for CSV-based uploads and document that time-of-day anomaly detection requires API-sourced transaction data.

### 2.3 🔴 AI Scores Not Wired into Loan Approval Flow

**The most critical integration gap for the "better loan decisions" requirement.**

**Current state:** `LoanApplication` has a property `CreditAssessmentId` (line 54, `src/VelocityCredit.Domain/Entities/Lending/LoanApplication.cs`) but it is declared with a comment `// Phase 4 Placeholder` and is **never populated or checked**.

**File:** `src/VelocityCredit.Application/Lending/Commands/LoanApplication/ReviewApplicationCommandHandler.cs`

The admin review handler approves or rejects applications based on:
- Application status (must be `UnderReview`) ✅
- Admin-supplied decision (`Approve` / `Reject`) ✅
- Notes, rejection reason, approved amount, conditions ✅

**What it does NOT check:**
- ❌ Whether a credit assessment exists for this application
- ❌ The `VelocityScore` or `RiskLevel` of the assessment
- ❌ Whether anomaly detection has been run on the borrower's transactions
- ❌ The borrower's financial health classification

**Required Changes:**

#### Option A — Advisory AI (Recommended for v1)
The AI assessment is surfaced to the admin reviewer but does not gate the decision. The admin sees the AI risk level and score alongside the application and makes the final call.

1. **Before review:** Ensure a `CreditAssessment` exists for the application. If not, prompt the admin to generate one first.
2. **Link assessment to application:** When `GetCreditScoreQueryHandler` creates a `CreditAssessment`, set `LoanApplication.CreditAssessmentId = assessment.Id`.
3. **Surface in admin detail view:** Modify `GetAdminApplicationDetailQuery` to include the linked `CreditAssessment` data (score, risk level, risk factors).
4. **Audit trail:** Record the AI score that was active at the time of approval in `ApplicationStatusHistory`.

#### Option B — Automated Guardrails (Future)
Add hard rules in `ReviewApplicationCommandHandler`:
- Auto-reject if `RiskLevel == VeryHigh` (P(default) > 60%).
- Require additional documentation if `RiskLevel == High`.
- Suggest lower amount if DTI > 40%.

### 2.4 🟡 AI Dashboard Returns Placeholder Data

**File:** `src/VelocityCredit.Application/AI/Queries/GetAiDashboard/GetAiDashboardQueryHandler.cs`

The entire handler returns hardcoded zeros:

```csharp
TotalPredictions = 0,
AverageInferenceMs = 0
```

**Required:** Query real data from:
- `CreditAssessments` table — count, grouped by date
- `AnomalyAlerts` table — count, severity breakdown
- `ChatConversations` / `ChatMessages` tables — volume, active users
- `AiMetrics` telemetry — inference times per model

### 2.5 🟡 Risk Factors and Improvement Suggestions Empty

**File:** `src/VelocityCredit.Application/AI/Queries/GetCreditScore/GetCreditScoreQueryHandler.cs`, lines 87-88

```csharp
RiskFactors = "[]",
ImprovementSuggestions = "[]",
```

These should be derived from:
- Feature importance values returned by the ONNX model (`scoreResult.FeatureImportance`)
- Financial statement data (high expense ratios, low savings)
- Borrower profile gaps (missing documents, low CIBIL score)

**Implementation:** Create a `RiskFactorDeriver` that maps top SHAP/importance values to human-readable risk factors and actionable suggestions.

---

## 3. Test Coverage Gaps

| Test | Status | Priority |
|------|--------|----------|
| ONNX service unit tests | ✅ Complete (4 services × multiple test cases) | — |
| Feature mapper unit tests | ✅ Complete (4 mappers) | — |
| Credit scoring with real borrower features (no hardcoding) | ❌ Missing | 🔴 P0 |
| AI score → loan application linkage integration test | ❌ Missing | 🔴 P0 |
| Admin review with AI assessment advisory test | ❌ Missing | 🟡 P1 |
| AI dashboard with real metrics | ❌ Missing | 🟡 P1 |
| Risk factor derivation logic | ❌ Missing | 🟡 P1 |

---

## 4. Summary of Work Required

| Task | Effort | Priority | Dependencies |
|------|--------|----------|-------------|
| Add demographic fields to `Borrower` and populate in credit score handler | Small | 🔴 P0 | — |
| Add `CreditBureauReport` entity for CIBIL data (or add fields to `Borrower`) | Medium | 🟡 P1 | — |
| Link `CreditAssessment` to `LoanApplication` in scoring handler | Small | 🔴 P0 | — |
| Surface AI assessment in admin application detail view | Small | 🔴 P0 | — |
| Implement `RiskFactorDeriver` for human-readable risk factors | Medium | 🟡 P1 | — |
| Implement real AI dashboard metrics | Medium | 🟡 P1 | — |
| Derive payment channel from transaction descriptions during parsing | Small | 🟢 P2 | GAP_01 |
