# Gap Analysis — Executive Summary

> **Repository:** `chethandvg/velocity_credit`  
> **Date:** 16 April 2026  
> **Objective:** Identify all gaps between the current codebase and the full requirements:  
> _"Log analyzer to process transaction data and generate smart financial statements (income, expenses, savings) and include AI-based analysis for better loan decisions and integrate an AI chatbot (API key required) for user interaction. All modules should be connected using orchestration-based design."_  
> **Target LLM:** OpenAI GPT-5.4 Nano

---

## Approach Change: GPT-Based Transaction Categorization

> ⚡ **Key Update:** Transaction categorization now uses **OpenAI GPT-5.4 Nano as the primary (direct) approach**, with the keyword-based engine demoted to a fallback. This change impacts GAP_01, GAP_02, GAP_04, and GAP_05.

### How It Works
1. Parse the uploaded CSV to extract all transaction rows
2. **De-duplicate descriptions** — extract unique `(Description, IsCredit)` pairs from all rows
3. **Send to GPT-5.4 Nano** — along with an expanded 30-category taxonomy and the credit/debit boolean flag for each description
4. **Receive categorizations** — GPT returns category, sub-category, confidence, and `isLikelyRecurring` for each unique description
5. **Apply to all rows** — build a lookup dictionary and map categories to every transaction record
6. If GPT is unavailable, **fall back to the keyword-based engine** automatically

### Why This Approach?
- **Accuracy**: GPT understands context ("GOOGLE *SERVICES" → Subscription, vs. keyword engine → Other)
- **Credit/Debit flag**: Resolves ambiguous descriptions (e.g., "INSURANCE" as income [claim] vs. expense [premium])
- **Cost**: ~$0.004 per statement (~100 unique descriptions at GPT-5.4 Nano pricing)
- **Latency**: 2–4 seconds for ~100 descriptions — acceptable within the upload flow
- **Expanded categories**: 30 categories (up from 16) enable richer financial statements with essential/discretionary expense separation, income source diversification, and debt obligation tracking

### Category Expansion: 16 → 30

| Type | Old Count | New Count | Key Additions |
|------|-----------|-----------|--------------|
| **Income** | 4 | 10 | Business Income, Dividend/Investment, Rental Income, Government Benefits, Gift/Family |
| **Expense** | 11 | 18 | Credit Card Payment, SIP/Mutual Fund, Dining & Food Delivery, Subscription & Memberships, Travel, Personal Care, Charity, Government & Tax |
| **Transfer/Other** | 1 | 2 | Transfer (Inter-Account), Uncategorized |

See [GAP_01 §2A.2](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a2--expanded-category-taxonomy) for the full taxonomy.

---

## Quick Status Dashboard

| Requirement Area | Status | Blocking Issue | Document |
|-----------------|--------|----------------|----------|
| **Log Analyzer** (transaction data processing) | 🔴 **Blocked** | Upload handler is a hard-coded stub; GPT categorization service not yet implemented | [GAP_01](./GAP_01_TRANSACTION_LOG_ANALYZER.md) |
| **Smart Financial Statements** (income/expense/savings) | 🟡 **Logic Ready, Pipeline Broken** | Generator exists but needs enhancement for expanded 30-category breakdowns; never called (blocked by GAP_01) | [GAP_02](./GAP_02_SMART_FINANCIAL_STATEMENTS.md) |
| **AI-Based Loan Decisions** (ONNX models + lending flow) | 🟡 **Models Work, Integration Missing** | Scores computed but not linked to loan approvals | [GAP_03](./GAP_03_AI_LOAN_DECISIONS.md) |
| **AI Chatbot & OpenAI Integration** (GPT-5.4 Nano) | 🟡 **Service Works, Config/Plugins Missing** | No AI config in appsettings; default model is `gpt-4o-mini` not `gpt-5.4-nano`; only 2 of 4+ plugins; GPT categorization service not yet built | [GAP_04](./GAP_04_AI_CHATBOT_OPENAI.md) |
| **Orchestration Design** (module integration) | 🔴 **Not Implemented** | Modules are isolated silos; no data flows between them; GPT categorization step needs to be integrated into the pipeline | [GAP_05](./GAP_05_ORCHESTRATION_DESIGN.md) |

---

## What Is Already Built (Strengths)

The codebase has significant foundational work complete:

### ✅ Fully Implemented & Tested
- **CSV Transaction Parser** — Auto-detects HDFC/SBI/ICICI banks, handles multiple date formats and currency symbols
- **Transaction Categorization Engine** — 16 keyword-based categories (Salary, EMI, Rent, Groceries, etc.) — **now demoted to fallback**; primary categorization moves to GPT-5.4 Nano with expanded 30-category taxonomy
- **Recurrence Detector** — Monthly, Bi-Weekly, Weekly pattern detection — **will be enhanced** with category-based recurrence signals from GPT
- **Financial Statement Generator** — Full income/expense/savings calculations, monthly trends, stability score, category breakdowns — **will be enhanced** with structured breakdowns (essential/discretionary/debt service)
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
| 1b | **GPT categorization service not implemented** — `ITransactionCategorizationAiService` does not exist | Primary categorization approach (GPT-based) cannot function; system limited to keyword fallback | [GAP_01 §2A](./GAP_01_TRANSACTION_LOG_ANALYZER.md#2a--gpt-based-transaction-categorization-direct-approach) / [GAP_04 §2.3](./GAP_04_AI_CHATBOT_OPENAI.md#23--gpt-based-transaction-categorization-service-new) | Medium |
| 2 | **No `AI` config section in `appsettings.json`** — chatbot defaults to FAQ-only mode; GPT categorization cannot function | Chatbot and categorization cannot use GPT-5.4 Nano without manual config | [GAP_04 §2.1](./GAP_04_AI_CHATBOT_OPENAI.md#21--no-ai-configuration-in-appsettings-files) | Small |
| 3 | **Default `ModelId` is `gpt-4o-mini`** not `gpt-5.4-nano` | Wrong model used even when API key is configured | [GAP_04 §2.2](./GAP_04_AI_CHATBOT_OPENAI.md#22--default-model-id-needs-update-to-gpt-54-nano) | Small |
| 4 | **`CreditAssessment` not linked to `LoanApplication`** — requires adding `LoanApplicationId` to `GetCreditScoreQuery`, updating the controller, and linking in the handler | AI scores exist but are invisible to the lending workflow | [GAP_03 §2.3](./GAP_03_AI_LOAN_DECISIONS.md#23--ai-scores-not-wired-into-loan-approval-flow) | Medium |
| 5 | **Financial statement generator needs enhancement** — lacks structured breakdowns (essential/discretionary/debt service) enabled by expanded 30-category taxonomy | Financial statements limited to basic category grouping; cannot compute DTI from transactions or distinguish essential vs. discretionary spending | [GAP_02 §2.3](./GAP_02_SMART_FINANCIAL_STATEMENTS.md#23--financial-statement-enhancement--leveraging-gpt-based-expanded-categories) | Medium |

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
Week 1 — Core Pipeline with GPT Categorization (P0 items)
├── Task 1: Implement GPT-Based Transaction Categorization Service
│   ├── Create ITransactionCategorizationAiService interface (Application layer)
│   ├── Create OpenAiTransactionCategorizationService (Infrastructure layer)
│   ├── Add TransactionCategorizationOptions to AiOptions
│   ├── Define expanded 30-category taxonomy constant
│   ├── Implement prompt engineering (system prompt + JSON mode)
│   ├── Register in DI via AddPhase4AiServices()
│   └── Test: successful categorization, API failure fallback, malformed response
│
├── Task 2: Implement UploadTransactionLogCommandHandler
│   ├── Wire: Parser → Extract unique descriptions → GPT Categorize → RecurrenceDetector → Generator
│   ├── Fallback: If GPT fails, use TransactionCategorizationEngine (keyword-based)
│   ├── Mark as ITransactionalCommand for DB transaction wrapping
│   └── Test: Happy path CSV, GPT fallback, malformed CSV, partial parse
│
├── Task 3: Enhance FinancialStatementGenerator for Expanded Categories
│   ├── Add new fields: EssentialFixedExpenses, DiscretionaryExpenses, DebtServiceTotal, etc.
│   ├── Implement income source classification (Primary/Passive/Government/Non-Recurring)
│   ├── Implement expense tier classification (Essential Fixed/Variable/Discretionary)
│   ├── Compute SustainableIncome, DTI from transactions, SavingsDisciplineScore
│   └── Update DTOs (FinancialStatementDto, IncomeAnalysisDto, ExpenseAnalysisDto)
│
├── Task 4: Add AI config section to appsettings.json
│   ├── Set ModelId to gpt-5.4-nano (chatbot + categorization)
│   ├── Add TransactionCategorization config block
│   ├── Document API key setup (User Secrets + env vars)
│   └── Update ChatbotOptions default ModelId
│
└── Task 5: Link CreditAssessment to LoanApplication
    ├── Add optional LoanApplicationId to GetCreditScoreQuery record
    ├── Update AiController (or add admin endpoint) to accept LoanApplicationId
    ├── Update GetCreditScoreQueryHandler to set LoanApplication.CreditAssessmentId
    └── Surface assessment in admin application detail view

Week 2 — Quality Improvements (P1 items)
├── Task 6: Add borrower demographic fields and populate in credit score handler
├── Task 7: Implement LoanProductPlugin for chatbot
├── Task 8: Implement EligibilityPlugin for chatbot
├── Task 9: Create RiskFactorDeriver for human-readable risk factors (leveraging expanded categories)
├── Task 10: Implement real AI dashboard metrics
├── Task 11: Update keyword engine to support 30 categories (for fallback consistency)
└── Task 12: Auto-regenerate financial statement after category override

Week 3 — Enhancements (P2 items)
├── Task 13: Add domain event for TransactionLogParsed
├── Task 14: Implement personalized chatbot plugins (financial summary with expanded categories, credit score)
└── Task 15: Enhance recurrence detector with category-based signals
```

---

## Architecture Alignment

The target architecture connects all modules through MediatR command handlers acting as orchestrators, with GPT-5.4 Nano serving as both the chatbot LLM and the transaction categorization engine:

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
   │ 2. Extract unique│       │ 2. Build features    │      │ 2. FAQ            │
   │    descriptions  │       │ 3. ONNX inference    │      │ 3. LoanProduct*   │
   │ 3. GPT Categorize│       │ 4. Persist assessment │      │ 4. Eligibility*   │
   │    (30 categories)       │ 5. Link to loan app  │      │                   │
   │    [fallback:    │       │                      │      │                   │
   │     keyword eng] │       │                      │      │                   │
   │ 4. Detect recur. │       └──────────┬───────────┘      └─────────┬─────────┘
   │ 5. Generate stmt │                  │                    * = Not yet implemented
   │    (expanded     │                  │                            │
   │     breakdowns)  │                  │                            │
   │ 6. Persist all   │                  │                            │
   └────────┬─────────┘                  │                            │
            │                            │                            │
            │        ┌───────────────────┘                            │
            │        │                                                │
            ▼        ▼                                                │
   ┌──────────────────────────────────────────────────────────────────┤
   │                      IUnitOfWork + Repositories                  │
   │  TransactionLogs, TransactionRecords, FinancialStatements,       │
   │  CreditAssessments, AnomalyAlerts, LoanApplications, etc.       │
   └──────────────────────────────────────────────────────────────────┘
            │                                                         │
            │  ┌──────────────────────────────────────────────────┐   │
            └─►│            OpenAI GPT-5.4 Nano                   │◄──┘
               │  • Transaction Categorization (batch, JSON mode)  │
               │  • Chatbot Conversations (multi-turn, SK plugins) │
               │  Shared API Key | Different configs per use case  │
               └──────────────────────────────────────────────────┘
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
