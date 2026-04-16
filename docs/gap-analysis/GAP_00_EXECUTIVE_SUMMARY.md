# Gap Analysis — Executive Summary

> **Repository:** `chethandvg/velocity_credit`  
> **Date:** 16 April 2026  
> **Objective:** Identify all gaps between the current codebase and the full requirements:  
> _"Log analyzer to process transaction data and generate smart financial statements (income, expenses, savings) and include AI-based analysis for better loan decisions and integrate an AI chatbot (API key required) for user interaction. All modules should be connected using orchestration-based design."_  
> **Target LLM:** OpenAI GPT-5.4 Nano

---

## Quick Status Dashboard

| Requirement Area | Status | Blocking Issue | Document |
|-----------------|--------|----------------|----------|
| **Log Analyzer** (transaction data processing) | 🔴 **Blocked** | Upload handler is a hard-coded stub | [GAP_01](./GAP_01_TRANSACTION_LOG_ANALYZER.md) |
| **Smart Financial Statements** (income/expense/savings) | 🟡 **Logic Ready, Pipeline Broken** | Generator exists but is never called (blocked by GAP_01) | [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| **AI-Based Loan Decisions** (ONNX models + lending flow) | 🟡 **Models Work, Integration Missing** | Scores computed but not linked to loan approvals | [GAP_03](./GAP_03_AI_LOAN_DECISIONS.md) |
| **AI Chatbot** (OpenAI GPT-5.4 Nano) | 🟡 **Service Works, Config/Plugins Missing** | No AI config in appsettings; default model is `gpt-4o-mini` not `gpt-5.4-nano`; only 2 of 4+ plugins implemented | [GAP_04](./GAP_04_AI_CHATBOT_OPENAI.md) |
| **Orchestration Design** (module integration) | 🔴 **Not Implemented** | Modules are isolated silos; no data flows between them | [GAP_05](./GAP_05_ORCHESTRATION_DESIGN.md) |

---

## What Is Already Built (Strengths)

The codebase has significant foundational work complete:

### ✅ Fully Implemented & Tested
- **CSV Transaction Parser** — Auto-detects HDFC/SBI/ICICI banks, handles multiple date formats and currency symbols
- **Transaction Categorization Engine** — 16 keyword-based categories (Salary, EMI, Rent, Groceries, etc.)
- **Recurrence Detector** — Monthly, Bi-Weekly, Weekly pattern detection
- **Financial Statement Generator** — Full income/expense/savings calculations, monthly trends, stability score, category breakdowns
- **4 ONNX ML Models** — Credit scoring, anomaly detection, financial health, loan recommendation — all deployed, loading, and producing inference results
- **Feature Mappers & Sanitizers** — Transforms domain data into model-ready float vectors
- **Model Integrity Verification** — SHA-256 hash checking against registry
- **Semantic Kernel Chatbot** — OpenAI + Ollama support, function calling, FAQ fallback
- **EMI Calculator Plugin & FAQ Plugin** — 15 FAQ entries, standard EMI formula
- **Chat Persistence** — Conversations + messages stored in DB, user-scoped
- **MediatR Pipeline** — Validation, performance monitoring, DB transactions, idempotency
- **Clean Architecture** — Domain/Application/Infrastructure/API layering, IUnitOfWork, FluentValidation, optimistic concurrency

### ✅ Supporting Infrastructure
- **179+ unit test files** covering parsers, generators, ONNX services, feature mappers, chatbot, domain entities
- **OpenTelemetry AI Metrics** (`AiMetrics`) — inference counters, chatbot message tracking, PII detection
- **Health Checks** — AI model service availability monitoring
- **Admin Dashboard Aggregation** — `DashboardAggregationService` for lending/payment/AI metrics

---

## Critical Gaps — Ordered by Priority

### 🔴 P0 — Must Fix (Blocks core functionality)

| # | Gap | Impact | Document | Effort |
|---|-----|--------|----------|--------|
| 1 | **Upload handler is a stub** — returns hardcoded failure | Entire analytics pipeline is non-functional; no transaction data can be processed | [GAP_01 §2](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2-the-critical-gap--uploadtransactionlogcommandhandler) | Medium |
| 2 | **No `AI` config section in `appsettings.json`** — chatbot defaults to FAQ-only mode | Chatbot cannot use GPT-5.4 Nano without manual config; developers get no guidance | [GAP_04 §2.1](./GAP_04_AI_CHATBOT_OPENAI.md#21--no-ai-configuration-in-appsettings-files) | Small |
| 3 | **Default `ModelId` is `gpt-4o-mini`** not `gpt-5.4-nano` | Wrong model used even when API key is configured | [GAP_04 §2.2](./GAP_04_AI_CHATBOT_OPENAI.md#22--default-model-id-needs-update-to-gpt-54-nano) | Small |
| 4 | **`CreditAssessment` not linked to `LoanApplication`** — requires adding `LoanApplicationId` to `GetCreditScoreQuery`, updating the controller, and linking in the handler | AI scores exist but are invisible to the lending workflow | [GAP_03 §2.3](./GAP_03_AI_LOAN_DECISIONS.md#23--ai-scores-not-wired-into-loan-approval-flow) | Medium |

### 🟡 P1 — Should Fix (Degrades quality of AI decisions)

| # | Gap | Impact | Document | Effort |
|---|-----|--------|----------|--------|
| 5 | **Credit score features partially hardcoded** — 14 of 18 features use placeholder values | ONNX model predictions are less accurate than they should be | [GAP_03 §2.1](./GAP_03_AI_LOAN_DECISIONS.md#21--credit-scoring-features-are-partially-hardcoded) | Medium |
| 6 | **Anomaly detection features hardcoded** — hour, channel, is_night all use defaults | Time-of-day and channel-based anomalies cannot be detected | [GAP_03 §2.2](./GAP_03_AI_LOAN_DECISIONS.md#22--anomaly-detection-features-partially-hardcoded) | Small |
| 7 | **Missing chatbot plugins** — `LoanProductPlugin` and `EligibilityPlugin` not implemented | Chatbot cannot answer personalized loan product or eligibility questions | [GAP_04 §2.3](./GAP_04_AI_CHATBOT_OPENAI.md#23--missing-chatbot-plugins-planned-in-phase-4-docs-not-implemented) | Medium |
| 8 | **AI Dashboard returns placeholder data** — all zeros | Admin cannot monitor AI model performance or chatbot usage | [GAP_03 §2.4](./GAP_03_AI_LOAN_DECISIONS.md#24--ai-dashboard-returns-placeholder-data) | Medium |
| 9 | **Risk factors and suggestions empty** — always `[]` | Users and admins get no actionable insights from credit scoring | [GAP_03 §2.5](./GAP_03_AI_LOAN_DECISIONS.md#25--risk-factors-and-improvement-suggestions-empty) | Medium |
| 10 | **No auto-regeneration after category override** | Financial statement becomes stale when user reclassifies transactions | [GAP_02 §2.2](./GAP_02_SMART_FINANCIAL_STATEMENTS.md#22--auto-regeneration-after-category-override) | Small |

### 🟢 P2 — Nice to Have (Enhances user experience)

| # | Gap | Impact | Document | Effort |
|---|-----|--------|----------|--------|
| 11 | No Excel/PDF parsers (only CSV) | Users with non-CSV statements cannot upload | [GAP_01 §3.1](./GAP_01_TRANSACTION_LOG_ANALYZER.md#31-no-excel--pdf-parsers) | Medium-Large |
| 12 | Chatbot cannot access borrower's financial data | No personalized financial summary, credit score, or application status via chat | [GAP_04 §2.4](./GAP_04_AI_CHATBOT_OPENAI.md#24--chatbot-has-no-access-to-borrowers-financial-data) | Medium |
| 13 | No background processing for large file uploads | Large bank statements (10K+ rows) may time out during synchronous parsing | [GAP_01 §3.3](./GAP_01_TRANSACTION_LOG_ANALYZER.md#33-no-background-processing-for-large-files) | Medium |
| 14 | No domain events for cross-module automation | Manual API calls required to trigger AI after upload; no automated pipeline | [GAP_05 §3.2](./GAP_05_ORCHESTRATION_DESIGN.md#32--gap-statement--ai-scoring-cross-module-trigger) | Medium |

---

## Recommended Implementation Order

```
Week 1 — Core Pipeline (P0 items)
├── Task 1: Implement UploadTransactionLogCommandHandler
│   ├── Wire: Parser → Categorizer → RecurrenceDetector → Generator
│   ├── Mark as ITransactionalCommand for DB transaction wrapping
│   └── Test: Happy path CSV, malformed CSV, partial parse
│
├── Task 2: Add AI config section to appsettings.json
│   ├── Set ModelId to gpt-5.4-nano
│   ├── Document API key setup (User Secrets + env vars)
│   └── Update ChatbotOptions default ModelId
│
└── Task 3: Link CreditAssessment to LoanApplication
    ├── Add optional LoanApplicationId to GetCreditScoreQuery record
    ├── Update AiController (or add admin endpoint) to accept LoanApplicationId
    ├── Update GetCreditScoreQueryHandler to set LoanApplication.CreditAssessmentId
    └── Surface assessment in admin application detail view

Week 2 — Quality Improvements (P1 items)
├── Task 4: Add borrower demographic fields and populate in credit score handler
├── Task 5: Implement LoanProductPlugin for chatbot
├── Task 6: Implement EligibilityPlugin for chatbot
├── Task 7: Create RiskFactorDeriver for human-readable risk factors
└── Task 8: Implement real AI dashboard metrics

Week 3 — Enhancements (P2 items)
├── Task 9: Add domain event for TransactionLogParsed
├── Task 10: Implement personalized chatbot plugins (financial summary, credit score)
└── Task 11: Auto-regenerate financial statement after category override
```

---

## Architecture Alignment

The target architecture connects all modules through MediatR command handlers acting as orchestrators:

```
                          ┌──────────────────────────────────┐
                          │       API Controllers             │
                          │  (Analytics, AI, Chatbot, Admin)  │
                          └──────────────┬───────────────────┘
                                         │ MediatR Send/Publish
                          ┌──────────────▼───────────────────┐
                          │     MediatR Pipeline              │
                          │  Validation → Transaction →       │
                          │  Performance → Handler            │
                          └──────────────┬───────────────────┘
                                         │
            ┌────────────────────────────┼────────────────────────────┐
            │                            │                            │
   ┌────────▼────────┐       ┌──────────▼──────────┐      ┌─────────▼─────────┐
   │ Upload Handler   │       │ Credit Score Handler │      │ Chatbot Service   │
   │ (Orchestrator)   │       │ (AI → Lending link)  │      │ (SK + Plugins)    │
   │                  │       │                      │      │                   │
   │ 1. Parse file    │       │ 1. Load borrower     │      │ 1. EMI Calculator │
   │ 2. Categorize    │       │ 2. Build features    │      │ 2. FAQ            │
   │ 3. Detect recur. │       │ 3. ONNX inference    │      │ 3. LoanProduct*   │
   │ 4. Generate stmt │       │ 4. Persist assessment │      │ 4. Eligibility*   │
   │ 5. Persist all   │       │ 5. Link to loan app  │      │                   │
   └─────────┬────────┘       └──────────┬───────────┘      └───────────────────┘
             │                            │                    * = Not yet implemented
             ▼                            ▼
   ┌──────────────────────────────────────────────────────────────────┐
   │                      IUnitOfWork + Repositories                  │
   │  TransactionLogs, TransactionRecords, FinancialStatements,       │
   │  CreditAssessments, AnomalyAlerts, LoanApplications, etc.       │
   └──────────────────────────────────────────────────────────────────┘
```

---

## Gap Analysis Documents

| Document | Focus Area | File |
|----------|-----------|------|
| GAP_01 | Transaction Log Analyzer Pipeline | [GAP_01_TRANSACTION_LOG_ANALYZER.md](./GAP_01_TRANSACTION_LOG_ANALYZER.md) |
| GAP_02 | Smart Financial Statement Generation | [GAP_02_SMART_FINANCIAL_STATEMENTS.md](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| GAP_03 | AI-Based Analysis for Loan Decisions | [GAP_03_AI_LOAN_DECISIONS.md](./GAP_03_AI_LOAN_DECISIONS.md) |
| GAP_04 | AI Chatbot & OpenAI API Integration | [GAP_04_AI_CHATBOT_OPENAI.md](./GAP_04_AI_CHATBOT_OPENAI.md) |
| GAP_05 | Orchestration-Based Design | [GAP_05_ORCHESTRATION_DESIGN.md](./GAP_05_ORCHESTRATION_DESIGN.md) |
