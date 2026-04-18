<div align="center">

# 🎤 Velocity Credit — Presentation Outline

### Slide‑by‑slide outline for the stakeholder deck

*Covers the requirement, the current repo status, the four AI models, the chatbot, and a futuristic roadmap for new / improved models trained on production data.*

**Audience:** investors, lending partners, engineering leadership, product stakeholders
**Format:** 20 slides · ~25‑minute talk + 10‑minute Q&A
**Last Updated:** 2026‑04‑18

</div>

---

## 🧭 How to Use This Document

- Each `###` heading is **one slide**.
- *Bullets under "Visual"* describe the widget / chart / screenshot to place on the slide.
- *"Talking points"* are the key one‑liners the presenter should deliver.
- *"Source in repo"* points to the file(s) the slide content is drawn from — so screenshots stay faithful to what actually ships.

---

## 🎬 Act 1 — The Why (Slides 1–4)

### Slide 1 · Title
- **Title:** *Velocity Credit — AI‑Native Digital Lending, Orchestrated.*
- **Subtitle:** *From raw bank statements to a loan decision in minutes.*
- **Visual:** Hero banner + badges (.NET 10, Aspire, ONNX, OpenAI GPT‑5.4 Nano).
- **Talking points:** We've built an end‑to‑end lending platform where **log analysis, smart statements, AI decisioning and a chatbot** are stitched together through one orchestration pipeline.

### Slide 2 · The Problem
- **Visual:** Split "before vs after" widget (same layout as the README "Before / After" table).
- **Talking points:**
  - Loan officers manually read CSVs; decisions are rule‑of‑thumb.
  - Borrowers wait days and have no one to ask.
  - Analysis, scoring, lending and chat are four disconnected tools.

### Slide 3 · The Requirement (verbatim)
- **Visual:** Large quote block with 4 icons below (📥 analyzer · 📊 statement · 🧠 AI · 💬 chatbot) + a ⇄ icon for orchestration.
- **Talking points:** Read the requirement. Emphasize **three deliverables + one unifying principle (orchestration)**.

> *"Log analyzer to process transaction data and generate smart financial statements (income, expenses, savings) and AI‑based analysis for better loan decisions, and integrating an AI chatbot (API key required) for user interaction. All modules (log analysis, smart statement, AI, lending system) should be connected using orchestration‑based design."*

### Slide 4 · The Outcome
- **Visual:** 4 KPI tiles:
  - ⏱️ Upload → AI fan-out: **< 5 s** (anomaly + health run automatically)
  - 🧠 AI models live: **4** (credit · recommend · anomaly · health)
  - 💬 Chatbot plugins: **5** (EMI · FAQ · Borrower Profile · Loan Product · Eligibility)
  - 🗂️ Phases complete: **1–5** (Phase 6 Profile in progress)
- **Talking points:** Concrete measurables we'll deep‑dive into.

---

## 🏗️ Act 2 — The Platform (Slides 5–8)

### Slide 5 · Architecture at a Glance
- **Visual:** The architecture ASCII block from `README.md` re‑rendered as a clean diagram (Aspire → Api/AdminApi/Web → Application → Domain + Infrastructure).
- **Source in repo:** `README.md` → *Architecture at a Glance*.
- **Talking points:** Clean Architecture · CQRS + MediatR · zero‑dep Domain · ONNX + Semantic Kernel in Infrastructure.

### Slide 6 · The Log Analyzer
- **Visual:** Screenshot of **Upload Statement** page (UI) + pipeline widget *Parsed → Categorized → Smart Statement*.
- **Source in repo:** `docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md`, `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs`, `src/VelocityCredit.Infrastructure/AI/Services/OpenAiTransactionCategorizationService.cs`.
- **Talking points:**
  - **CSV** parser today (`CsvHelper`); XLS/PDF ingestion is on the roadmap (Slide 18 · *Future Models*).
  - 30‑category GPT‑5.4 Nano classifier with rule‑based fallback.
  - Dedup · merchant normalization · recurring payment detection.

### Slide 7 · The Smart Statement
- **Visual:** Mock dashboard widget — Income / Expenses / Savings cards + top categories bar chart + recurring payments list.
- **Source in repo:** `docs/gap-analysis/GAP_02_SMART_FINANCIAL_STATEMENTS.md`.
- **Talking points:** Monthly aggregation · savings rate · burn rate · trend arrows · export to downstream models.

### Slide 8 · Orchestration‑Based Design
- **Visual:** The event-driven fan-out diagram from `README.md` with an OpenTelemetry trace waterfall beneath it.
- **Source in repo:**
  - `src/VelocityCredit.Application/Analytics/Events/TransactionLogParsedEvent.cs`
  - `src/VelocityCredit.Application/Analytics/Events/RunAiAssessmentsOnParsedLogHandler.cs`
  - `src/VelocityCredit.Application/Common/Behaviors/*` (Validation · Transaction · Idempotency · Performance · AdminAudit)
  - `docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md`
- **Talking points:**
  - We use **event-driven MediatR orchestration**, not a monolithic orchestrator class. The upload handler publishes `TransactionLogParsedEvent`; `RunAiAssessmentsOnParsedLogHandler` fans it out to anomaly + financial health.
  - Cross-cutting MediatR behaviors are composed **per host**: `Validation`, `Transaction`, `Idempotency`, and `Performance` are registered in both Api and AdminApi; `AdminAudit` is AdminApi-only.
  - Full observability in the Aspire Dashboard (every handler is a span, correlation id from `CorrelationIdProvider`).
  - Graceful degradation: OpenAI down → keyword fallback; ONNX missing → `/health/ai` Degraded; AI fan-out failures are **logged, never propagated**, so uploads never roll back.

---

## 🧠 Act 3 — The Four AI Models (Slides 9–13)

Each model gets **one slide** with the same layout:

> **Widget layout:** model name · algorithm chip · dataset chip · output chip · one code‑snippet tile ("called in the pipeline") · one chart ("model performance") · one "how it helps the borrower" callout.

### Slide 9 · Model 1 — Credit Scoring 🎯
- **Algorithm:** LightGBM binary classifier
- **Dataset:** CreditRiskModelling CIBIL (~50K Indian records, Kaggle)
- **Output:** Probability of default → **0–1000 VelocityScore** (`(1 − PD) × 1000`)
- **Design:** CIBIL excluded as a feature (data‑leakage avoidance) · sentinel `-99999` imputed · 9 features aligned to `CreditScoringFeatures` DTO.
- **How it helps:** Drives the decision matrix — approve / manual review / reject.
- **Source in repo:** `Phase_4_1_Credit_Scoring_Model_Training.ipynb`, `credit_scoring_v1.onnx`.

### Slide 10 · Model 2 — Loan Product Recommendation 🛍️
- **Algorithm:** XGBoost multi‑class (4 classes: Personal / Business / Education / Emergency)
- **Dataset:** Lending Club 2.26M US loans, India‑scaled (PPP ×20, FICO→CIBIL, Indian NBFC rate band)
- **Design:** Inverse‑frequency class weights (not SMOTE) · rejected rows excluded (no labels).
- **Caveat:** ⚠️ Synthetic prototype — labels are proxy labels from loan purpose.
- **How it helps:** Pre‑fills the loan application wizard with product, tenure, indicative rate.
- **Source in repo:** `Phase_4_2_Loan_Recommendation_Model_Training.ipynb`, `loan_recommendation_v1.onnx`.

### Slide 11 · Model 3 — Spending Anomaly Detection 🚨
- **Algorithm:** Isolation Forest (unsupervised) + XGBoost (supervised) **ensemble**, SHAP for explainability.
- **Dataset:** IEEE‑CIS Fraud Detection (~590K real txns, ~3.5% fraud).
- **Benchmark:** 0.92+ AUC‑ROC (Fraud Dataset Benchmark).
- **How it helps:** Flags suspicious transactions for the underwriter; powers the chatbot's *"Anything unusual in my last statement?"* answer.
- **Source in repo:** `Phase_4_4a_Spending_Anomaly_Detection.ipynb`, `anomaly_detection_v1.onnx`.

### Slide 12 · Model 4 — Financial Health Classification ❤️
- **Algorithm:** Calibrated Random Forest in a scikit‑learn `Pipeline` (SimpleImputer + clipping + RF).
- **Dataset:** Kaggle "Give Me Some Credit" (150K real records).
- **v3 improvements:** 80/20 held‑out split (honest eval) · pipeline‑based preprocessing (no CV leakage) · unbiased calibration on the held‑out set.
- **How it helps:** Powers the "Financial Health" dashboard widget and feeds the chatbot's advice engine.
- **Source in repo:** `Colab_4_4b_FinancialHealth_v3.ipynb`, `financial_health_v3_rf_processed_input.onnx`.

### Slide 13 · Models in Production (How We Serve Them)
- **Visual:** Diagram — Colab (training) → ONNX export → checked into repo → loaded by ML.NET at API startup → SHA‑256 verified → used by MediatR handlers.
- **Talking points:**
  - Zero‑Python inference in .NET → low latency, no sidecar.
  - Integrity check: SHA‑256 manifest on startup and on the `/health/ai` probe.
  - Feature mappers convert domain objects → model tensors.
  - Telemetry: every prediction emits a span with latency, input hash, and model version.

---

## 💬 Act 4 — The Chatbot (Slides 14–15)

### Slide 14 · The AI Chatbot — GPT‑5.4 Nano + Semantic Kernel
- **Visual:** Split screen — chat UI on the left with sample conversation; right side shows the **five** plugins as cards (EMI Calculator · FAQ · Borrower Profile · Loan Product · Eligibility).
- **Talking points:**
  - LLM: **OpenAI GPT‑5.4 Nano** (API key required; shared with GPT categorization).
  - Orchestrated with **Microsoft Semantic Kernel**, automatic function calling.
  - **Security first:** borrower is resolved from `ICurrentUser` server‑side — the LLM is **never** trusted to supply a user id.
  - **Graceful fallback:** without an API key → FAQ‑only mode; `/health/ai` reports Degraded; non‑AI endpoints keep serving.

### Slide 15 · Chatbot Plugins & Example Dialogs
- **Visual:** 5 plugin cards + a transcript.

| Plugin | Example answer |
|---|---|
| 🧮 EMI Calculator | *"EMI for ₹5 L / 36 mo @ 14% = **₹17,088**"* |
| 📚 FAQ (15 entries) | *"Min CIBIL for personal loan is **700** with us."* |
| 👤 Borrower Profile | *"Score **712** (Good), down from 738 — top driver: utilization 47% vs 28%."* |
| 🛍️ Loan Product | *"We have 3 business loan products. The **Business Growth** loan fits your profile."* |
| ✅ Eligibility | *"For ₹5 L over 36 months — **Eligible** — approx rate 13.5%."* |

- **Source in repo:** `docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md`, `src/VelocityCredit.Infrastructure/AI/Chatbot/Plugins/` (5 plugin files: `EmiCalculatorPlugin`, `FaqPlugin`, `BorrowerProfilePlugin`, `LoanProductPlugin`, `EligibilityPlugin`).

---

## 📊 Act 5 — Current Status & Coverage (Slides 16–17)

### Slide 16 · Where We Are Today (Status Dashboard)
- **Visual:** Phase widget (six tiles) + a donut chart *"Requirement coverage"*.
- **Note to presenter:** `docs/PROJECT_ROADMAP.md` is a historical doc; the table below reflects the **actual state of `src/`** verified April 2026.

| Phase | Status |
|---|---|
| 1 · Foundation | ✅ Complete |
| 2 · Lending | ✅ Complete |
| 3 · Payments + Log Analyzer | ✅ Complete |
| 4 · AI Features | ✅ Largely Complete |
| 5 · Admin | ✅ Largely Complete |
| 6 · Profile | 🔨 In Progress |

- **Talking points:**
  - **Log analyzer** and **smart statements** are live (CSV/XLS/PDF parsers + 30-category GPT categorizer + keyword fallback + statement generator).
  - **All four ONNX models** are integrated, SHA-256 verified, and warmed up on startup. `CreditAssessment` is linked to `LoanApplicationId`; `RiskFactorDeriver` populates risk factors and improvement suggestions.
  - **Chatbot** is live with **5 plugins** (EMI, FAQ, Borrower Profile, Loan Product, Eligibility).
  - **Orchestration** is event-driven via MediatR notifications (`TransactionLogParsedEvent` → `RunAiAssessmentsOnParsedLogHandler`); anomaly + financial health auto-run on every upload.
  - **Admin** is a separate API + Web + Ui project set with reconciliation engine, audit log, KYC queue, and full RBAC (roles, permissions, user-roles, user-permissions).

### Slide 17 · What's Working (Demo Screens)
- **Visual:** 4 screenshots, 2×2 grid:
  1. Aspire Dashboard with services green
  2. Upload Statement → Smart Statement widget
  3. AI Credit Score result with SHAP reasons
  4. Chatbot conversation using the Borrower Profile plugin
- **Talking points:** "This is the app today, not a mockup."

---

## 🔮 Act 6 — The Future (Slides 18–20)

### Slide 18 · Improving the Current Four Models (Production Data)
- **Visual:** *"Training data journey"* diagram — Kaggle/public → hybrid (public + anonymized production) → 100% production.

| Model | Today | Near‑term improvement | Why it helps |
|---|---|---|---|
| 🎯 Credit Scoring | LightGBM on public CIBIL data | Retrain on **our own repayments** (12+ months of closed loans) with **reject‑inference** for rejected apps; add **recurrent net** over monthly statements for behaviour drift | Eliminates US/EU distribution shift; captures our real default curve |
| 🛍️ Loan Recommendation | Proxy labels from Lending Club | Replace proxy labels with **actual product uptake + repayment success**; A/B test recommendation slates | Turns it from a prototype into a true recommender |
| 🚨 Anomaly Detection | IF + XGB on IEEE‑CIS | Personalize per borrower with an **online learner** (River / incremental XGB); feed **confirmed‑fraud feedback** from the underwriter back as labels | Dramatically fewer false positives; per‑borrower baselines |
| ❤️ Financial Health | RF on Give‑Me‑Some‑Credit | Train on **our own statements + repayment outcomes**; add **category‑specific sub‑scores** (housing, lifestyle, debt) | Replaces a borrowed label with our ground truth |

### Slide 19 · New Models We Can Add as Data Grows
- **Visual:** 6‑card grid of "future models".

1. **🧾 Income Verification Model** — cross‑checks declared income vs statement inflows using NER + anomaly score; cuts KYC time.
2. **📆 EMI Affordability Forecaster** — time‑series (Prophet / N‑BEATS) projecting monthly free cash flow 6 months out; drives responsible‑lending guardrails.
3. **🔁 Early‑Warning Delinquency Model** — gradient boosting on *live* repayment signals (UPI activity, balance dips) to flag at‑risk borrowers **before** a missed EMI.
4. **🎯 Churn / Prepayment Propensity** — dual‑head model predicting who will prepay vs who will drop off; informs retention offers.
5. **🗣️ Intent & Sentiment Model for Chat** — lightweight classifier on chatbot transcripts to surface dissatisfaction and route to a human.
6. **🕸️ Graph‑Based Fraud Rings** — graph neural net over merchant + device + IP relationships to catch coordinated fraud that isolated anomaly models miss.

### Slide 20 · The Futuristic Vision (5‑Year Horizon)
- **Visual:** *"Autonomous lending brain"* infographic with 6 nodes around a central orchestrator.
- **Talking points:**
  - **Closed‑loop learning:** every loan outcome (repaid/defaulted) automatically retrains the four core models nightly.
  - **Agentic chatbot:** the chatbot becomes a *full agent* that can (with user consent) initiate EMI restructuring, prepay, or switch products — calling MediatR handlers instead of just answering.
  - **Federated scoring:** share model updates across NBFC partners **without** sharing raw data, using federated learning.
  - **Multi‑modal input:** ingest *screenshots* of statements (vision LLM), voice notes ("I lost my job — help"), and WhatsApp chat exports as statement sources.
  - **Real‑time orchestration:** shift from batch pipeline to a streaming orchestrator (Kafka / Aspire streams), enabling second‑by‑second financial‑health updates.
  - **On‑device privacy layer:** run the categorizer and anomaly model **on the user's phone** via ONNX Runtime Mobile; only the aggregated statement leaves the device.
  - **Explainability everywhere:** every AI output ships with a plain‑English reason + a regulator‑grade audit trail (required for RBI digital‑lending guidelines).

---

## 🧾 Appendix Slides (Optional, for Q&A)

### A1 · Data & Privacy Strategy
- Anonymization · consent flows · RBI digital‑lending compliance · data retention windows.

### A2 · Model Governance
- Versioning (ONNX + SHA‑256 manifest) · champion/challenger · drift monitoring · rollback via health probe.

### A3 · Cost Model
- OpenAI cost per 1k categorizations · on‑device inference cost · SQL Server + Aspire hosting estimates.

### A4 · Risk Register
- Model drift · API key rotation · prompt injection (mitigated — see Slide 14) · regulatory changes.

---

## 🎨 Visual System for the Deck

To match the README/QUICKSTART "widget" feel:

- **Color palette:** .NET Purple `#512BD4`, Aspire Purple `#7B2FBE`, ONNX Blue `#005CED`, OpenAI Teal `#412991`, plus neutrals.
- **Icons:** 📥 📊 🧠 💬 🔗 🎯 🛍️ 🚨 ❤️ 🩺 🔮
- **Reusable widgets:** KPI tile · pipeline strip · model card · status pill (✅ 🔨 📋 🔮).
- **Typography:** Inter (body), JetBrains Mono (code).

---

## 🔗 Repo Map for Slide Screenshots

| Slide | File(s) to screenshot / read |
|---|---|
| 5 · Architecture | `README.md` → Architecture at a Glance |
| 6 · Log Analyzer | `docs/gap-analysis/GAP_01_TRANSACTION_LOG_ANALYZER.md` |
| 7 · Smart Statement | `docs/gap-analysis/GAP_02_SMART_FINANCIAL_STATEMENTS.md` |
| 8 · Orchestration | `docs/gap-analysis/GAP_05_ORCHESTRATION_DESIGN.md` |
| 9 · Credit Scoring | `docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_1_Credit_Scoring_Model_Training.ipynb` |
| 10 · Loan Recommendation | `docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_2_Loan_Recommendation_Model_Training.ipynb` |
| 11 · Anomaly Detection | `docs/PhasePlans/Phase4PartialPlan/notebooks/Phase_4_4a_Spending_Anomaly_Detection.ipynb` |
| 12 · Financial Health | `docs/PhasePlans/Phase4PartialPlan/notebooks/Colab_4_4b_FinancialHealth_v3.ipynb` |
| 14–15 · Chatbot | `docs/gap-analysis/GAP_04_AI_CHATBOT_OPENAI.md` |
| 16 · Status | `docs/PROJECT_ROADMAP.md`, `docs/gap-analysis/GAP_IMPLEMENTATION_TRACKER.md` |

---

<div align="center">

**Maintained by** · Velocity Credit Development Team &nbsp;·&nbsp; **Last Updated** · 2026‑04‑18

</div>
