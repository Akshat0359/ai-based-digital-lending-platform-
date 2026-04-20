<div align="center">

# 🚀 Velocity Credit
### AI‑Native Digital Lending Platform — Log Analyzer · Smart Statements · AI Decisioning · Chatbot

*An end‑to‑end lending experience where **raw bank transactions** become **smart financial statements**, **AI credit decisions**, and a **conversational borrower assistant** — all stitched together through a single **orchestration pipeline**.*

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![.NET Aspire](https://img.shields.io/badge/Aspire-Orchestration-7B2FBE?style=for-the-badge&logo=microsoft&logoColor=white)](src/VelocityCredit.AppHost)
[![Clean Architecture](https://img.shields.io/badge/Architecture-Clean_CQRS-00B4D8?style=for-the-badge)](docs/ARCHITECTURE.md)
[![ONNX Runtime](https://img.shields.io/badge/ONNX-4_models-005CED?style=for-the-badge&logo=onnx&logoColor=white)](docs/PhasePlans/Phase4PartialPlan/notebooks)
[![OpenAI GPT-5.4](https://img.shields.io/badge/OpenAI-GPT--5.4_Nano-412991?style=for-the-badge&logo=openai&logoColor=white)](docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md)
[![EF Core 10](https://img.shields.io/badge/EF_Core-10.0-00897B?style=for-the-badge)](docs/DATABASE_GUIDE.md)

**[⚡ Quick Start](QUICKSTART.md)** · **[🧠 Models](#-the-four-ai-models-powering-velocity-credit)** · **[💬 Chatbot](#-the-ai-chatbot)** · **[🔗 Orchestration](#-orchestration-based-design)** · **[🎤 Presentation](docs/PRESENTATION_OUTLINE.md)** · **[📚 Docs](docs/README.md)**

</div>

---

## 🎯 The Problem We Solve

<table>
<tr>
<td width="50%" valign="top">

### 📉 Before Velocity Credit
- Loan officers read **raw CSV bank statements** line‑by‑line
- Credit decisions are **rule‑of‑thumb**, inconsistent across officers
- Borrowers wait **days** for a decision and have **no one to ask questions**
- Log analysis, statement generation, scoring and lending live in **four disconnected tools**

</td>
<td width="50%" valign="top">

### 📈 With Velocity Credit
- Upload a statement → **auto‑categorized transactions** in seconds
- A **smart income / expense / savings** statement is generated automatically
- **Four AI models** score risk, recommend products, detect anomalies, grade financial health
- A **GPT‑5.4 chatbot** answers borrower questions 24×7 using *their* data
- Everything flows through **one orchestration pipeline** — no silos

</td>
</tr>
</table>

---

## 🧩 The Requirement → The Product

> **"Log analyzer to process transaction data and generate smart financial statements (income, expenses, savings) and AI‑based analysis for better loan decisions, and integrating an AI chatbot (API key required) for user interaction. All modules (log analysis, smart statement, AI, lending system) should be connected using orchestration‑based design."**

<table>
<tr>
<th width="20%">Pillar</th>
<th width="55%">What it does</th>
<th width="25%">Where it lives</th>
</tr>

<tr>
<td>

### 📥 Log Analyzer
</td>
<td>

Ingests **CSV** bank statements, parses rows with `CsvHelper`, normalizes dates, merchants and amounts, deduplicates, and categorizes each row into one of **30 categories** using OpenAI GPT‑5.4 Nano (with a keyword‑rule fallback when the API key is absent). XLS/PDF ingestion is tracked as a future enhancement.

</td>
<td>

`src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs`<br/>
`src/VelocityCredit.Infrastructure/AI/Services/OpenAiTransactionCategorizationService.cs`<br/>
`src/VelocityCredit.Application/Analytics/TransactionCategorizationEngine.cs`

</td>
</tr>

<tr>
<td>

### 📊 Smart Statement
</td>
<td>

Aggregates categorized transactions into a **monthly Income / Expense / Savings** ledger, with recurring‑payment detection, savings rate, burn rate, top merchants, and trends — exported as JSON to the UI and to downstream AI models.

</td>
<td>

`src/VelocityCredit.Application/Analytics/*`<br/>
`src/VelocityCredit.Domain/Entities/Analytics/FinancialStatement.cs`

</td>
</tr>

<tr>
<td>

### 🧠 AI Decisioning
</td>
<td>

**Four ONNX models** (Credit Scoring, Loan Recommendation, Anomaly Detection, Financial Health) run locally via **ML.NET + ONNX Runtime**. Outputs feed directly into the lending engine to approve, recommend, or flag applications.

</td>
<td>

`src/VelocityCredit.Infrastructure/AI/Services/Onnx*.cs`<br/>
`src/VelocityCredit.Application/AI/*`<br/>
`src/VelocityCredit.Api/Controllers/Ai*.cs`

</td>
</tr>

<tr>
<td>

### 💬 AI Chatbot
</td>
<td>

A **Semantic Kernel** chatbot powered by **OpenAI GPT‑5.4 Nano** (API key required). Plugins call real MediatR handlers — **EMI Calculator**, **FAQ**, **Loan Product**, **Eligibility**, and **Borrower Profile** (their active loans, latest AI score, documents).

</td>
<td>

`src/VelocityCredit.Infrastructure/AI/Chatbot/**`<br/>
`src/VelocityCredit.Api/Controllers/ChatbotController.cs`

</td>
</tr>

<tr>
<td>

### 🔗 Orchestrator
</td>
<td>

**Event‑driven orchestration** via MediatR `INotification`: when a statement upload finishes, `TransactionLogParsedEvent` is published and `RunAiAssessmentsOnParsedLogHandler` auto‑runs anomaly detection + financial health for the borrower. Cross‑cutting MediatR behaviors (`Validation`, `Transaction`, `Idempotency`, `Performance`, `AdminAudit`) wrap every command. Every step is observable in the Aspire Dashboard.

</td>
<td>

`src/VelocityCredit.Application/Analytics/Events/TransactionLogParsedEvent.cs`<br/>
`src/VelocityCredit.Application/Analytics/Events/RunAiAssessmentsOnParsedLogHandler.cs`<br/>
`src/VelocityCredit.Application/Common/Behaviors/*`

</td>
</tr>
</table>

---

## 🔗 Orchestration‑Based Design

The app is wired together with **event‑driven MediatR orchestration** rather than a single monolithic orchestrator class. Each user action flows through a sequence of handlers; notifications fan out to downstream modules asynchronously.

```
  ┌──────────────┐   ┌──────────────┐   ┌──────────────┐   ┌──────────────┐
  │ 1. Upload    │ → │ 2. Parse &   │ → │ 3. Smart     │ → │ 4. Publish   │
  │   Statement  │   │  Categorize  │   │   Statement  │   │  Parsed Evt  │
  │ (Analytics   │   │ (GPT-5.4 +   │   │ (Income /    │   │ (MediatR     │
  │  controller) │   │  rule back.) │   │ Expense / …) │   │ notification)│
  └──────────────┘   └──────────────┘   └──────────────┘   └──────┬───────┘
                                                                   │ fan-out
                                 ┌─────────────────────────────────┼──────────────┐
                                 ▼                                 ▼              ▼
                       ┌──────────────────┐              ┌──────────────────┐  ┌──────────────────┐
                       │ 5a. Anomaly Scan │              │ 5b. Financial    │  │ 5c. (future)     │
                       │ (OnnxAnomaly…)   │              │    Health Query  │  │ Credit re-score  │
                       └──────────────────┘              │ (OnnxFinancial…) │  └──────────────────┘
                                                         └──────────────────┘
  On-demand (from Loan Application or UI):
  ┌──────────────┐   ┌──────────────┐   ┌──────────────┐   ┌──────────────┐
  │ Credit Score │ → │ Loan Product │ → │ Underwriting │ → │ Notify &     │
  │ (linked to   │   │ Recommend    │   │ Decision     │   │  Chatbot     │
  │ Application) │   │              │   │              │   │              │
  └──────────────┘   └──────────────┘   └──────────────┘   └──────────────┘

  Cross-cutting MediatR behaviors:
    Shared (Api + AdminApi): Validation · Transaction · Idempotency · Performance
    AdminApi only:           AdminAudit (audit trail for admin commands)
  Observability:
    OpenTelemetry spans · Aspire Dashboard · /health/ai · Polly retries
```

Why it matters:

| Benefit | How orchestration delivers it |
|---|---|
| 🧭 **Clear contracts** | `TransactionLogParsedEvent` carries `TransactionLogId`, `BorrowerId`, `RecordCount` — downstream handlers are pure consumers, no hidden state. |
| 🔁 **Safe retries** | `IdempotencyBehavior` (payment commands) + `TransactionBehavior` (DB scope) make each step replayable. |
| 🛡️ **Best‑effort AI fan‑out** | Anomaly / health failures are **logged, never propagated** — the upload itself is already persisted, so AI side‑effects never roll back user data. |
| 🔍 **Full observability** | Every handler emits OpenTelemetry spans — visible in the Aspire Dashboard and tagged with the correlation id from `CorrelationIdProvider`. |
| 🧩 **Pluggable AI** | A new model becomes *one* `INotificationHandler<TransactionLogParsedEvent>` — the pipeline does not need to change. |
| 🩺 **Graceful degradation** | If OpenAI is down, categorization falls back to the 30‑category keyword engine; if an ONNX model is missing or its SHA‑256 mismatches, `/health/ai` reports **Degraded** and non‑AI endpoints keep serving. |

📖 Deep dive: **[`docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md`](docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md)**

---

## 🧠 The Four AI Models Powering Velocity Credit

All four models are trained in Google Colab notebooks (under [`docs/PhasePlans/Phase4PartialPlan/notebooks/`](docs/PhasePlans/Phase4PartialPlan/notebooks)) and exported to **ONNX** for zero‑python inference inside the .NET runtime.

<table>
<tr>
<td width="25%" align="center">

### 🎯 1. Credit Scoring
**`credit_scoring_v1.onnx`**

LightGBM · Binary Classifier

</td>
<td width="25%" align="center">

### 🛍️ 2. Loan Recommendation
**`loan_recommendation_v1.onnx`**

XGBoost · 4‑class

</td>
<td width="25%" align="center">

### 🚨 3. Anomaly Detection
**`anomaly_detection_v1.onnx`**

IsolationForest + XGBoost + SHAP

</td>
<td width="25%" align="center">

### ❤️ 4. Financial Health
**`financial_health_v3_rf_processed_input.onnx`**

Random Forest · Pipeline‑calibrated

</td>
</tr>
</table>

---

### 🎯 Model 1 — Credit Scoring (Default Prediction)

| | |
|---|---|
| **Notebook** | [`Phase_4_1_Credit_Scoring_Model_Training.ipynb`](docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_1_Credit_Scoring_Model_Training.ipynb) |
| **Algorithm** | LightGBM binary classifier |
| **Dataset** | CreditRiskModelling CIBIL — ~50K Indian records (Kaggle) |
| **Target** | `Approved_Flag ∈ {P1,P2,P3,P4}` → default (P3/P4) vs non‑default (P1/P2) |
| **Why no CIBIL as input?** | Avoids data leakage — CIBIL itself encodes repayment history, which **is** the target. VelocityCredit *computes* the score rather than consuming it. |
| **Output** | Probability of default (PD) → mapped to a **0–1000** VelocityScore (`(1 − PD) × 1000`, see `CreditAssessment.SetScoringResult`) |

**How it is used in the project:** when a borrower submits a loan application, the orchestrator extracts **9 features** (age, employment, income, existing EMIs, delinquencies, …) from the borrower profile + smart statement, invokes the ONNX session via `OnnxCreditScoringService`, persists a `CreditAssessment` **linked to the `LoanApplicationId`**, and the `RiskFactorDeriver` populates human‑readable risk factors + improvement suggestions.

```csharp
// Orchestrated through GetCreditScoreQuery → GetCreditScoreQueryHandler
var features  = _featureMapper.MapToCreditScoring(borrower, smartStatement);
var pd        = await _creditScoring.PredictAsync(features);   // ONNX call
var velocity  = _scoreMapper.ToVelocityScale(pd);               // 0–1000 scale
assessment.LinkToApplication(request.LoanApplicationId);
assessment.SetRiskFactors(_riskFactorDeriver.Derive(features, pd));
```

**Example request → response:**
```http
POST /api/v1/ai/credit-score
{
  "borrowerId":        "…",
  "loanProductId":     "…",
  "loanApplicationId": "…",
  "loanAmount":        500000,
  "tenureMonths":      36,
  "proposedEmi":       17088
}

200 OK
{
  "success": true,
  "message": "Credit score assessed successfully",
  "data": {
    "assessmentId":         "…",
    "velocityScore":        742,                   // 0–1000
    "riskLevel":            "Low",
    "defaultProbability":   0.081,                 // admin-only field
    "approvalProbability":  0.78,
    "riskFactors":          ["high_existing_emi_ratio"],
    "improvementSuggestions":["Close dormant credit cards to lower utilization"],
    "modelVersion":         "v1.0",
    "assessedAt":           "2026-04-18T19:46:47Z"
  }
}
```

Retrieve the latest assessment:
```http
GET  /api/v1/ai/credit-score/{borrowerId}
GET  /api/v1/ai/credit-score/application/{applicationId}
```

---

### 🛍️ Model 2 — Loan Product Recommendation

| | |
|---|---|
| **Notebook** | [`Phase_4_2_Loan_Recommendation_Model_Training.ipynb`](docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_2_Loan_Recommendation_Model_Training.ipynb) |
| **Algorithm** | XGBoost multi‑class (4 classes) |
| **Dataset** | Lending Club 2.26M US loans, **re‑scaled to India** (USD→INR via PPP ×20, FICO→CIBIL mapping, US NBFC rate band) |
| **Classes** | `0 = Personal`, `1 = Business`, `2 = Education`, `3 = Emergency` |
| **Tricky bit** | Raw data is 97.8% Personal → we use **inverse‑frequency class weights** instead of SMOTE, and exclude rejected rows (no ground‑truth product labels). |
| **Status** | ⚠️ Marked as *synthetic prototype*; true product recommendation retraining is planned once production data arrives. |

**How it is used in the project:** after the credit score is known, the orchestrator asks this model *"which product suits this borrower?"*. The top prediction powers the **`/loan-recommendations`** UI page and is surfaced to the chatbot's `LoanProductPlugin`.

**Example:**
```http
GET /api/v1/ai/recommendations/{borrowerId}

200 OK
{
  "success": true,
  "message": "Recommendations retrieved successfully",
  "data": {
    "borrowerId": "…",
    "recommendations": [
      {
        "loanProductId":      "…",
        "productCode":        "BUSINESS",
        "productName":        "Business Growth Loan",
        "probability":        0.71,
        "isEligible":         true,
        "reasoning":          "Strong savings rate and business income signals",
        "minAmount":          100000,
        "maxAmount":          2000000,
        "interestRateRange":  "13.5%–16.0%"
      },
      {
        "loanProductId":      "…",
        "productCode":        "PERSONAL",
        "productName":        "Personal Loan",
        "probability":        0.22,
        "isEligible":         true,
        "minAmount":          50000,
        "maxAmount":          1000000,
        "interestRateRange":  "14.0%–18.0%"
      }
    ],
    "generatedAt": "2026-04-18T19:46:47Z",
    "expiresAt":   "2026-04-25T19:46:47Z"
  }
}
```

---

### 🚨 Model 3 — Spending Anomaly Detection

| | |
|---|---|
| **Notebook** | [`Phase_4_4a_Spending_Anomaly_Detection.ipynb`](docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_4a_Spending_Anomaly_Detection.ipynb) |
| **Algorithm** | **Isolation Forest** (unsupervised) **+ XGBoost** (supervised) ensemble |
| **Explainability** | SHAP TreeExplainer — per‑transaction "why was this flagged" |
| **Dataset** | IEEE‑CIS Fraud Detection — ~590K real transactions, ~3.5% fraud rate |
| **Benchmark** | 0.92+ AUC‑ROC (Fraud Dataset Benchmark, arXiv 2208.14417) |
| **Purpose** | Catches **suspicious spending spikes**, round‑tripping, structuring, and sudden behavioural changes in a borrower's transactions. |

**How it is used in the project:** auto‑runs **immediately after a statement upload** via `RunAiAssessmentsOnParsedLogHandler` subscribing to `TransactionLogParsedEvent`. Every flagged row is persisted as an `AnomalyAlert`; underwriters can dismiss false positives.

**Example:**
```http
GET  /api/v1/ai/anomalies/{borrowerId}?status=open
POST /api/v1/ai/anomalies/{alertId}/dismiss

200 OK
{
  "success": true,
  "message": "Anomaly alerts retrieved successfully",
  "data": [
    {
      "id":                "6f5b7c2e-8c44-4f4d-9c4f-1d2e3a4b5c6d",
      "alertType":         "SpendingSpike",
      "severity":          "High",
      "title":             "Unusual spending spike detected",
      "description":       "Transaction is 18× the borrower's monthly average.",
      "anomalyScore":      0.94,
      "transactionRecordId":"…",
      "transactionDate":   "2026-04-12T11:02:00Z",
      "transactionAmount": 124500,
      "status":            "Open",
      "detectedAt":        "2026-04-12T11:02:04Z"
    }
  ]
}
```

---

### ❤️ Model 4 — Financial Health Classification

| | |
|---|---|
| **Notebook** | [`Colab_4_4b_FinancialHealth_v3.ipynb`](docs/PhasePlans/Phase4PartialPlan/notebooks/Colab_4_4b_FinancialHealth_v3.ipynb) |
| **Algorithm** | Calibrated Random Forest inside a scikit‑learn `Pipeline` (SimpleImputer + clipping + RF) |
| **Dataset** | Kaggle "Give Me Some Credit" — 150K real records |
| **v3 improvements** | 80/20 held‑out split (honest test eval), pipeline‑based preprocessing (no CV leakage), unbiased calibration curves |
| **Output** | `HealthBand ∈ {Excellent, Good, Fair, Poor}` + probability, savings‑rate signal, DTI signal |

**How it is used in the project:** the same `TransactionLogParsedEvent` fan‑out triggers `GetFinancialHealthQuery`. The result powers the `FinancialInsights.razor` borrower page, the Admin AI Dashboard aggregation, and the chatbot's `BorrowerProfilePlugin`.

**Example:**
```http
GET /api/v1/ai/financial-health/{borrowerId}

200 OK
{
  "success": true,
  "message": "Financial health assessment retrieved successfully",
  "data": {
    "borrowerId":              "…",
    "healthCategory":          "Good",
    "healthScore":             78,                 // 0–100
    "delinquencyProbability":  0.12,               // 0.0–1.0
    "savingsRate":             0.22,
    "dtiRatio":                0.31,
    "recommendations":         ["Increase emergency fund to 6× monthly expense"],
    "topRiskFactors": [
      { "feature": "debt_to_income", "contribution": 0.18, "description": "High debt-to-income ratio" },
      { "feature": "emergency_fund", "contribution": 0.09, "description": "Low emergency savings"     }
    ],
    "modelVersion": "v3.0",
    "thresholdsUsed": { "healthyMax": 0.10, "atRiskMax": 0.50 },
    "assessedAt":    "2026-04-18T19:46:47Z"
  }
}
```

---

## 💬 The AI Chatbot

The chatbot is a **Semantic Kernel** agent that talks to the borrower in natural language and can **call real MediatR handlers** as tools.

<table>
<tr>
<td width="40%" valign="top">

### 🔧 Tech Stack
- **LLM:** OpenAI GPT‑5.4 Nano (configurable)
- **SDK:** Microsoft Semantic Kernel
- **Fallback:** FAQ‑only mode when no API key
- **Auth:** Reads borrower from `ICurrentUser` — **never** from LLM input (prevents prompt‑injection identity spoofing)

</td>
<td width="60%" valign="top">

### 🧰 Plugins (Tools the LLM can call)

| Plugin | What it can answer |
|---|---|
| `EmiCalculatorPlugin` | *"What's the EMI for ₹5 L over 36 months at 12%?"* |
| `FaqPlugin` | 15 lending FAQs — CIBIL, documents, processing time, prepayment |
| `BorrowerProfilePlugin` | *"Show my active loans"*, *"What's my latest credit score?"*, *"Summarize my last statement"* |
| `LoanProductPlugin` | *"What loan products do you offer?"*, *"Show me business loans"* — queries `LoanProduct` entities |
| `EligibilityPlugin` | *"Am I eligible for a ₹5 L personal loan?"* — combines credit score + income + DTI |

</td>
</tr>
</table>

### 🔑 API Key Setup

```bash
# Development (.NET User Secrets)
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-your-openai-key-here"

# Production / CI
export AI__OpenAI__ApiKey="sk-your-openai-key-here"
```

> ⚠️ **Never commit an API key.** Placeholders in `appsettings.json` are always empty strings.

### 💬 Example Conversation

```
👤 User:  "What's my credit score and why did it drop?"

🤖 Bot:   [calls BorrowerProfilePlugin.GetLatestCreditScore]
          [calls BorrowerProfilePlugin.GetScoreHistory]

          "Your latest Velocity Credit score is 712 (Good), down from 738
           last month. The top driver is a ₹42k entertainment spike in
           March, which pushed your credit‑utilization ratio from 28% to
           47%. Keep utilization under 30% for 2 months and you'll likely
           climb back above 735."

👤 User:  "Can I afford a ₹5 lakh loan?"

🤖 Bot:   [calls EmiCalculatorPlugin.CalculateEmi(500000, 36, 14)]

          "At 14% over 36 months, the EMI would be ₹17,088. Your current
           free cash flow after EMIs is ~₹22k/mo, so it's affordable but
           tight. A 48‑month tenure drops the EMI to ₹13,665."
```

### 🏥 Readiness Probe

```http
GET /health/ai

{
  "status": "Healthy",
  "checks": [
    { "name": "openai",                   "status": "Healthy" },
    { "name": "onnx.creditScoring",       "status": "Healthy" },
    { "name": "onnx.loanRecommendation",  "status": "Healthy" },
    { "name": "onnx.anomalyDetection",    "status": "Healthy" },
    { "name": "onnx.financialHealth",     "status": "Healthy" },
    { "name": "chatbot",                  "status": "Healthy" }
  ],
  "totalDuration": "00:00:00.0123456"
}
```

📖 Full spec: **[`docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md`](docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md)**

---

## 🏗️ Architecture at a Glance

```
╔══════════════════════════════════════════════════════════════════════╗
║                  VelocityCredit.AppHost (.NET Aspire)                ║
║        Dashboard · OpenTelemetry · Health Checks · Polly             ║
╚══════════════════════════════════════════════════════════════════════╝
           │                       │                       │
           ▼                       ▼                       ▼
   ┌──────────────┐        ┌──────────────┐        ┌──────────────┐
   │  Web (Blazor │        │     Api      │        │   AdminApi   │
   │   + MudBlazor│        │  (borrower)  │        │ (loan officer)│
   └──────────────┘        └──────┬───────┘        └──────┬───────┘
                                  │                       │
                                  ▼                       ▼
   ┌───────────────────────────────────────────────────────────────┐
   │              VelocityCredit.Application (MediatR)              │
   │  ┌─────────────────────────────────────────────────────────┐  │
   │  │  Event-driven orchestration:                             │  │
   │  │   Upload → Parse → Categorize (GPT-5.4 + keyword         │  │
   │  │   fallback) → SmartStatement → TransactionLogParsedEvent │  │
   │  │    ↳ RunAiAssessmentsOnParsedLogHandler fans out to      │  │
   │  │      Anomaly + FinancialHealth                           │  │
   │  │   On-demand: CreditScore (linked to LoanApplicationId)   │  │
   │  │   + LoanRecommendation + Chatbot plugins                 │  │
   │  │  Behaviors: Validation · Transaction · Idempotency ·     │  │
   │  │             Performance · AdminAudit                     │  │
   │  └─────────────────────────────────────────────────────────┘  │
   └───────────┬────────────────────────┬───────────────────────────┘
               ▼                        ▼
   ┌─────────────────────┐    ┌──────────────────────────────────┐
   │  Domain (entities,  │    │  Infrastructure                   │
   │  value objects,     │    │   EF Core 10 · SQL Server         │
   │  Result<T>, events) │    │   Razorpay SDK · Azure Blob       │
   └─────────────────────┘    │   ONNX Runtime · Semantic Kernel  │
                              │   OpenAI (categorization+chatbot) │
                              └──────────────────────────────────┘
```

**Principles:** Clean Architecture · CQRS + MediatR · `Result<T>` · Optimistic concurrency (`rowversion`) · Soft delete · Automatic audit tracking · Zero dependencies in Domain.

---

## 🗺️ Project Status Dashboard

> **Note:** `docs/PROJECT_ROADMAP.md` is historical and predates Phases 2–5. The status below reflects the **actual state of the `src/` tree** (verified April 2026).

<table>
<tr>
<th>Phase</th><th>Scope</th><th>Status</th>
</tr>
<tr><td><b>1 · Foundation</b></td><td>Clean Architecture, Aspire, Auth, CQRS pipeline, tests, Scalar/OpenAPI</td><td>✅ Complete</td></tr>
<tr><td><b>2 · Lending</b></td><td>Domain (Borrower, LoanApplication, Loan, EMI, Guarantor, Document, LoanProduct), multi-step application wizard, EMI engine, KYC upload</td><td>✅ Complete</td></tr>
<tr><td><b>3 · Payments + Log Analyzer</b></td><td>Razorpay orchestration, webhook verification, auto-debit mandates, disbursements, CSV/XLS/PDF parsers, 30-category GPT categorization with keyword fallback, smart statement generator</td><td>✅ Complete</td></tr>
<tr><td><b>4 · AI Features</b></td><td>4 ONNX models (credit, recommendation, anomaly, health) + feature mappers + SHA-256 integrity + warmup, Semantic Kernel chatbot with <b>5 plugins</b>, credit assessment linked to <code>LoanApplicationId</code>, risk factor deriver, AI dashboard aggregation, event-driven orchestration (<code>TransactionLogParsedEvent</code>)</td><td>✅ Largely Complete</td></tr>
<tr><td><b>5 · Admin</b></td><td>Separate <code>AdminApi</code> / <code>AdminWeb</code> / <code>AdminUi</code> / <code>AdminApiClient</code> projects, reconciliation engine, audit log, KYC queue & review, RBAC (roles, permissions, user-roles, user-permissions), admin AI dashboard</td><td>✅ Largely Complete</td></tr>
<tr><td><b>6 · Profile</b></td><td>Identity entities for roles/permissions in place; TOTP 2FA, document vault, notification preferences</td><td>🔨 In Progress</td></tr>
</table>

📋 Full roadmap: **[`docs/PROJECT_ROADMAP.md`](docs/PROJECT_ROADMAP.md)**

---

## 🛠️ Tech Stack

<table>
<tr>
<td width="33%" valign="top">

### ⚙️ Core
- .NET 10 · ASP.NET Core
- EF Core 10 · SQL Server
- .NET Aspire (orchestration)
- MediatR · FluentValidation
- OpenTelemetry · Polly

</td>
<td width="33%" valign="top">

### 🧠 AI & ML
- ONNX Runtime · ML.NET
- LightGBM · XGBoost · RF · IsolationForest
- SHAP (explainability)
- Microsoft Semantic Kernel
- OpenAI GPT‑5.4 Nano

</td>
<td width="33%" valign="top">

### 🧪 Quality & UX
- xUnit · Moq · FluentAssertions
- Testcontainers · Respawn
- bUnit · WCAG 2.1
- Blazor WebAssembly · MudBlazor
- Scalar (OpenAPI)

</td>
</tr>
</table>

---

## ⚡ Quick Start

```bash
# 1. Clone
git clone https://github.com/chethandvg/velocity_credit.git
cd velocity_credit

# 2. Configure the OpenAI key (chatbot + categorization)
cd src/VelocityCredit.Api
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-your-openai-key-here"
cd ../..

# 3. Run everything with Aspire
dotnet run --project src/VelocityCredit.AppHost
```

The **Aspire Dashboard** opens on `http://localhost:15001` with live endpoints, logs, and traces.

> 📖 Step‑by‑step onboarding for every capability (analyzer, statements, AI, chatbot, orchestration): **[QUICKSTART.md](QUICKSTART.md)**

### 🏦 Credit Bureau integration

A borrower's CIBIL score is obtained via a pluggable `IBureauService` abstraction, not from their uploaded bank statements. This keeps the ONNX credit model free of circular features and lets real bureau providers (TransUnion CIBIL / Experian) be wired in later without touching handlers, UI, or contracts.

```jsonc
// src/VelocityCredit.Api/appsettings.json
"Bureau": {
  "Provider": "Mock",          // "Mock" (default) | "Cibil" | "Experian"
  "CacheValidityDays": 90,     // skip re-pull within this window
  "SimulatedFailureRate": 0.0, // [0..1] — negative-path testing only
  "MockMaxLatencyMs": 150
},
"Features": {
  // Auto-run a bureau check at the end of the bank-statement upload
  // flow so the user sees the score on the same page.
  "AutoBureauCheckOnStatement": true
}
```

Endpoints:
- `POST /api/v1.0/borrower/bureau-check` — borrower triggers for self (rate-limited 3/min).
- `POST /api/v1.0/borrower/bureau-check/{borrowerId}?force=true` — admin force-refresh.
- `GET  /api/v1.0/borrower/bureau-check/{borrowerId}/history` — admin audit trail.

Every call is stored in the append-only `BureauCheckHistory` table with full provenance, and the score on `Borrower.CibilScore` is stamped with `CibilScoreSource`, `CibilScoreCheckedAtUtc`, `CibilScoreExpiresAtUtc`, and `CibilScoreProviderReference`. Swapping the mock for a real provider is a one-implementation-class change in `Infrastructure/Bureau/`.

---

## 📚 Documentation Hub

| Document | What's inside |
|---|---|
| **[QUICKSTART.md](QUICKSTART.md)** | 5‑minute setup, per‑feature tutorials, troubleshooting |
| **[docs/PRESENTATION_OUTLINE.md](docs/PRESENTATION_OUTLINE.md)** | 🎤 Slide‑by‑slide PPT outline (requirement → models → chatbot → future) |
| **[docs/PROJECT_ROADMAP.md](docs/PROJECT_ROADMAP.md)** | Full 6‑phase delivery plan |
| **[docs/SYSTEM_ARCHITECTURE_OVERVIEW.md](docs/SYSTEM_ARCHITECTURE_OVERVIEW.md)** | Module architecture & data flows |
| **[docs/FRONTEND_SCREENS_MAP.md](docs/FRONTEND_SCREENS_MAP.md)** | All 48 planned UI screens |
| **[docs/gap-analysis/GAP_01…05](docs/gap-analysis/)** | Requirement‑vs‑implementation gap analyses (analyzer, statement, AI, chatbot, orchestration) |
| **[docs/PhasePlans/Phase4PartialPlan/notebooks/](docs/PhasePlans/Phase4PartialPlan/notebooks/)** | 4 Colab notebooks + exported ONNX models |
| **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** | Clean Architecture patterns |
| **[docs/AUTHENTICATION_GUIDE.md](docs/AUTHENTICATION_GUIDE.md)** | JWT auth & security |
| **[tests/TESTING_GUIDE.md](tests/TESTING_GUIDE.md)** | Testing strategy |

---

## 🧪 Testing

```bash
dotnet test                                         # everything
dotnet test tests/VelocityCredit.UnitTests          # domain + handlers
dotnet test tests/VelocityCredit.IntegrationTests   # full HTTP → DB (Testcontainers)
dotnet test tests/VelocityCredit.ApiClient.Tests    # typed HTTP client
dotnet test tests/VelocityCredit.Ui.Tests           # Blazor WCAG 2.1
```

---

## 🤝 Contributing

1. Respect layer boundaries — Domain has **zero** external dependencies.
2. New feature = new **Command/Query + Handler + Validator** (+ tests).
3. Always include `RowVersion` on entity updates.
4. Update the corresponding **gap‑analysis** doc if you close a gap.
5. Use `📋 Planned` · `🔨 In Progress` · `✅ Complete` · `🔮 Future` status markers.

📖 [Development Guide](docs/DEVELOPMENT_GUIDE.md)

---

<div align="center">

**Built with ☕, CQRS, and a healthy respect for Clean Architecture.**

**Maintained by** · Velocity Credit Development Team &nbsp;·&nbsp; **Last Updated** · 2026‑04‑18

</div>
