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

Ingests **CSV / XLS / PDF** bank statements, parses rows with `CsvHelper` / `EPPlus` / `PdfPig`, normalizes dates, merchants and amounts, deduplicates, and categorizes each row into one of **30 categories** using OpenAI GPT‑5.4 Nano (with a keyword‑rule fallback when the API key is absent).

</td>
<td>

`VelocityCredit.Infrastructure/Analytics/*`<br/>
`OpenAiTransactionCategorizationService`<br/>
`TransactionCategorizationEngine`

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

`Application/Analytics/*`<br/>
`Domain/Entities/Analytics/SmartStatement.cs`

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

`Infrastructure/AI/Onnx/*`<br/>
`Application/AI/Features/*`<br/>
`src/VelocityCredit.Api/Controllers/Ai*.cs`

</td>
</tr>

<tr>
<td>

### 💬 AI Chatbot
</td>
<td>

A **Semantic Kernel** chatbot powered by **OpenAI GPT‑5.4 Nano** (API key required). Plugins call real MediatR handlers — EMI Calculator, FAQ, and **Borrower Profile** (their active loans, latest AI score, documents).

</td>
<td>

`Infrastructure/AI/Chatbot/*`<br/>
`Api/Controllers/ChatbotController.cs`

</td>
</tr>

<tr>
<td>

### 🔗 Orchestrator
</td>
<td>

A single **`LoanDecisionOrchestrator`** runs the end‑to‑end pipeline: *Upload → Parse → Categorize → Smart Statement → Credit Score → Anomaly Check → Financial Health → Product Recommendation → Underwriting → Notify*. Every step is observable in the Aspire Dashboard.

</td>
<td>

`Application/Orchestration/*`<br/>
MediatR pipeline behaviors (`Validation`, `Transaction`, `Idempotency`, `Performance`)

</td>
</tr>
</table>

---

## 🔗 Orchestration‑Based Design

Instead of four silos, every user action flows through **one pipeline**. Each step publishes an event and passes a typed context object to the next.

```
  ┌──────────────┐   ┌──────────────┐   ┌──────────────┐   ┌──────────────┐
  │ 1. Upload    │ → │ 2. Parse &   │ → │ 3. Smart     │ → │ 4. AI Models │
  │   Statement  │   │  Categorize  │   │   Statement  │   │  (4× ONNX)   │
  └──────────────┘   └──────────────┘   └──────────────┘   └──────────────┘
                                                                   │
                                                                   ▼
  ┌──────────────┐   ┌──────────────┐   ┌──────────────┐   ┌──────────────┐
  │ 8. Notify &  │ ← │ 7. Underwrite│ ← │ 6. Decision  │ ← │ 5. Explain & │
  │  Chatbot     │   │  & EMI Plan  │   │   Matrix     │   │  Risk Flags  │
  └──────────────┘   └──────────────┘   └──────────────┘   └──────────────┘

  Cross‑cutting:  ValidationBehavior · TransactionBehavior · IdempotencyBehavior
                  PerformanceBehavior · OpenTelemetry traces · Polly retries
```

Why it matters:

| Benefit | How orchestration delivers it |
|---|---|
| 🧭 **Single source of truth** | A `LoanDecisionContext` value‑object threads every step; no hidden state. |
| 🔁 **Safe retries** | `IdempotencyBehavior` + `TransactionBehavior` make each step replayable. |
| 🔍 **Full observability** | Every step emits OpenTelemetry spans — visible in the Aspire Dashboard. |
| 🧩 **Pluggable AI** | Adding a 5th model is *one* MediatR handler, no refactor of the pipeline. |
| 🛡️ **Graceful degradation** | If OpenAI is down, categorization falls back to rules; if an ONNX model is missing, `/health/ai` reports **Degraded** and the endpoint still serves. |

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
| **Output** | Probability of default (PD) → mapped to a 300–900 Velocity Credit score |

**How it is used in the project:** when a borrower submits an application, the orchestrator extracts **9 features** (age, employment, income, existing EMIs, delinquencies, …) from the smart statement and loan profile, invokes the ONNX session, and feeds the PD into the decision matrix.

```csharp
// Example (conceptual) — pipeline step 5
var features = _featureMapper.MapToCreditScoring(borrower, smartStatement);
var pd       = _creditScoring.PredictAsync(features);          // ONNX call
var cibilLike = _scoreMapper.ToCibilScale(pd);                  // 300–900
orchestrationCtx.SetAttribute("CreditScore", cibilLike);
```

**Example request → response:**
```http
POST /api/v1/ai/credit-score
{ "borrowerId": "…", "includeExplanation": true }

200 OK
{ "score": 742, "band": "Good", "probabilityOfDefault": 0.081,
  "topReasons": ["low_utilization_ratio", "stable_tenure", "no_recent_delinquency"] }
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

**How it is used in the project:** after the credit score is known, the orchestrator asks this model *"which product suits this borrower?"*. The top prediction drives the **Loan Application wizard** to pre‑fill the product, amount range, and tenure.

**Example:**
```http
POST /api/v1/ai/loan-recommendation
{ "borrowerId": "…", "requestedAmount": 250000 }

200 OK
{ "recommendedProduct": "Business", "confidence": 0.71,
  "alternatives": [ {"product":"Personal","confidence":0.22} ],
  "suggestedTenureMonths": 36, "suggestedRate": 14.5 }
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

**How it is used in the project:** step 5 of the orchestration pipeline. Every transaction from the uploaded statement is scored; any row above the threshold creates an `AnomalyAlert` entity and is attached to the loan application for the underwriter to review. The chatbot can also surface *"Was there anything unusual in my last statement?"*.

**Example:**
```http
POST /api/v1/ai/anomaly-scan
{ "statementId": "…" }

200 OK
{ "flaggedCount": 3,
  "alerts": [
    { "txnId": "…", "score": 0.94, "reason": "Amount 18× monthly avg, new merchant",
      "category": "Entertainment", "shapTopFeatures": ["amt_zscore","merchant_novelty"] }
  ]}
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

**How it is used in the project:** drives the **"Financial Health" widget** on the borrower dashboard, and feeds the chatbot's profile plugin so it can say *"Your financial health is **Fair** — lowering EMIs by ₹3,000/mo would move you to **Good**."*.

**Example:**
```http
POST /api/v1/ai/financial-health
{ "borrowerId": "…" }

200 OK
{ "band": "Good", "score": 0.78,
  "signals": { "savingsRate": 0.22, "debtToIncome": 0.31, "expenseVolatility": 0.11 },
  "advice": ["Increase emergency fund to 6× monthly expense"] }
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
{ "openAi": "Healthy",
  "onnxModels": { "creditScoring":"Healthy", "loanRecommendation":"Healthy",
                  "anomalyDetection":"Healthy", "financialHealth":"Healthy" },
  "chatbot": "Healthy" }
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
   │  │  LoanDecisionOrchestrator                                │  │
   │  │   └─ Upload → Parse → Categorize → SmartStatement →     │  │
   │  │      CreditScore → Anomaly → Health → Recommend →        │  │
   │  │      Underwrite → Notify                                 │  │
   │  │  Cross‑cutting: Validation · Transaction · Idempotency  │  │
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

<table>
<tr>
<th>Phase</th><th>Scope</th><th>Status</th>
</tr>
<tr><td><b>1 · Foundation</b></td><td>Clean Architecture, Aspire, Auth, CQRS, tests</td><td>✅ Complete</td></tr>
<tr><td><b>2 · Lending</b></td><td>Loan lifecycle, EMI engine, KYC, admin review</td><td>✅ Complete</td></tr>
<tr><td><b>3 · Payments + Log Analyzer</b></td><td>Razorpay orchestration, statement parsing, 30‑category taxonomy</td><td>✅ Complete</td></tr>
<tr><td><b>4 · AI Features</b></td><td>4 ONNX models, Semantic Kernel chatbot, health probes</td><td>🔨 In Progress</td></tr>
<tr><td><b>5 · Admin</b></td><td>Reconciliation engine, audit trail, officer workflow</td><td>📋 Planned</td></tr>
<tr><td><b>6 · Profile</b></td><td>TOTP 2FA, document vault, notifications</td><td>📋 Planned</td></tr>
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
