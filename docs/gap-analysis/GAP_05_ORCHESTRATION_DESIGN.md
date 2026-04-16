# GAP 05 — Orchestration-Based Design

> **Priority:** 🔴 Critical — No end-to-end orchestration exists; modules operate as isolated silos  
> **Requirement:** "All modules (log analysis, smart statement, AI, lending system) should be connected using orchestration-based design"  
> **Current Status:** Individual MediatR pipeline behaviors exist (validation, transaction, idempotency, performance), and a `PaymentOrchestrationContext` is defined. However, there is no orchestrator or pipeline connecting log analysis → smart statement → AI scoring → lending system → chatbot.

---

## 1. What Is Already Built (Partial Orchestration Infrastructure)

### 1.1 MediatR Pipeline Behaviors — ✅ Registered

**Registration in:** `src/VelocityCredit.Api/Program.cs` (lines 45-49) and `src/VelocityCredit.AdminApi/Program.cs` (lines 29-35)

| Behavior | File | Purpose |
|----------|------|---------|
| `ValidationBehavior<,>` | `src/VelocityCredit.Application/Common/Behaviors/ValidationBehavior.cs` | Runs FluentValidation before every handler |
| `PerformanceBehavior<,>` | `src/VelocityCredit.Application/Common/Behaviors/PerformanceBehavior.cs` | Logs slow requests (> 500ms) |
| `TransactionBehavior<,>` | `src/VelocityCredit.Application/Common/Behaviors/TransactionBehavior.cs` | Wraps `ITransactionalCommand` in a DB transaction with rollback |
| `IdempotencyBehavior<,>` | `src/VelocityCredit.Application/Common/Behaviors/IdempotencyBehavior.cs` | Deduplicates payment commands by receipt key |

### 1.2 Payment Orchestration Context — ✅ Defined

**File:** `src/VelocityCredit.Domain/ValueObjects/PaymentOrchestrationContext.cs` (39 lines)

Provides step tracking, audit trail, and cross-step data sharing for payment pipelines:

```csharp
public void AdvanceTo(string step)           // Tracks pipeline progression
public void SetAttribute(string key, object) // Cross-step data sharing
public T? GetAttribute<T>(string key)        // Retrieve shared data
```

This pattern demonstrates the team's understanding of orchestration but is only applied to payments.

### 1.3 DI Composition — ✅ Well Structured

**File:** `src/VelocityCredit.Infrastructure/DependencyInjection.cs`

Services are organized by phase:

| Method | Registers |
|--------|----------|
| `AddPhase2LendingServices()` | Lending repositories |
| `AddPhase3Services()` | Payment, analytics, notification repositories + parsers + categorization + recurrence |
| `AddPhase4AiServices()` | ONNX services, feature mappers, chatbot, telemetry, warmup, health checks |
| `AddPhase5AdminServices()` | Admin dashboard, audit, reconciliation |

### 1.4 Domain Events Infrastructure — ✅ Not Utilized

MediatR supports `INotification` for domain events, but no domain events are published in the current codebase. This could enable event-driven orchestration (e.g., `TransactionLogParsedEvent` triggers statement generation).

---

## 2. The Missing Orchestration — Module Integration Map

### Current State: Isolated Silos

```
┌─────────────────┐    ┌─────────────────┐    ┌─────────────────┐    ┌─────────────────┐
│  Log Analyzer    │    │  Smart Statement │    │  AI Models      │    │  Lending System  │
│  (CSV Parser,    │    │  (Generator,     │    │  (Credit Score,  │    │  (Applications,  │
│   Categorizer,   │    │   Query Handlers)│    │   Anomaly,       │    │   Reviews,       │
│   Recurrence)    │    │                  │    │   Health, Recs)  │    │   Approvals)     │
│                  │    │                  │    │                  │    │                  │
│  ❌ Upload       │    │  ❌ Never called │    │  ❌ Not linked   │    │  ❌ Ignores AI   │
│     handler      │    │     from upload  │    │     to lending   │    │     assessments  │
│     stubbed      │    │                  │    │                  │    │                  │
└─────────────────┘    └─────────────────┘    └─────────────────┘    └─────────────────┘
         │                                                                     │
         └─────────── NO DATA FLOWS BETWEEN MODULES ──────────────────────────┘
```

### Target State: Orchestrated Pipeline (Updated for GPT Categorization)

```
┌─────────────────────────────────────────────────────────────────────────────────────┐
│                         Transaction Processing Orchestrator                          │
│  (MediatR handler — coordinates the full lifecycle including GPT categorization)     │
└──────┬──────────────────┬───────────────────┬───────────────────┬───────────────────┘
       │                  │                   │                   │
       ▼                  ▼                   ▼                   ▼
  ┌─────────┐      ┌────────────┐      ┌────────────┐      ┌──────────────┐
  │ Step 1:  │      │ Step 2:    │      │ Step 3:    │      │ Step 4:      │
  │ Parse &  │ ───► │ GPT AI     │ ───► │ Generate   │ ───► │ Run AI       │
  │ Extract  │      │ Categorize │      │ Financial  │      │ Assessment   │
  │ Upload   │      │ (30 cats)  │      │ Statement  │      │ (optional)   │
  └─────────┘      └────────────┘      └────────────┘      └──────────────┘
                         │                                         │
                         │ fallback                                ▼
                   ┌─────▼──────┐                           ┌────────────┐
                   │ Keyword    │                           │ Step 4b:   │
                   │ Engine     │                           │ Anomaly    │
                   │ (offline)  │                           │ Detection  │
                   └────────────┘                           └────────────┘
```

---

## 3. Specific Orchestration Gaps

### 3.1 🔴 GAP: Upload → Parse → GPT Categorize → Statement (Primary Pipeline)

**What's missing:** A single coordinated flow from file upload to financial statement creation, now including GPT-based AI categorization as the primary approach.

**Current:** `UploadTransactionLogCommandHandler` is a stub (returns failure). Even if it were implemented, it only needs to call the existing components in sequence — this is orchestration work, not new feature work.

**Recommended approach — Command Orchestrator Pattern:**

The `UploadTransactionLogCommandHandler` itself becomes the orchestrator for this pipeline:

```
UploadTransactionLogCommandHandler
  ├── 1. Persist raw file (IFileStorageService)
  ├── 2. Create TransactionLog entity (Pending)
  ├── 3. Resolve parser (TransactionParserResolver)
  ├── 4. Parse file (ITransactionParser.ParseAsync)
  ├── 5. Extract unique (Description, IsCredit) pairs from parsed rows
  ├── 6. GPT Categorize (ITransactionCategorizationAiService.CategorizeAsync)
  │       ├── Send unique descriptions + credit/debit flags + 30-category taxonomy
  │       ├── Receive: category, subCategory, confidence, isLikelyRecurring per description
  │       └── On failure: fall back to TransactionCategorizationEngine (keyword-based)
  ├── 7. Apply categories to all rows → create TransactionRecord entities
  ├── 8. Detect recurrence (RecurrenceDetector + category-based recurrence signals)
  ├── 9. Generate FinancialStatement (FinancialStatementGenerator) with expanded breakdowns
  ├── 10. Update TransactionLog status (Parsed/PartiallyParsed/Failed)
  └── 11. SaveChangesAsync (single DB transaction via ITransactionalCommand)
```

This follows the same pattern as `RecordEmiPaymentCommandHandler` which orchestrates the payment flow using `PaymentOrchestrationContext`.

**Key orchestration change from previous spec:** Step 6 is new — the GPT categorization call is an async external API call within the pipeline. The orchestrator must handle:
- API latency (2–4 seconds for ~100 descriptions)
- API failure (graceful fallback to keyword engine)
- Response parsing errors (fall back per-description if needed)
- Token/rate limits (batch descriptions into chunks of 100 if > 100 unique descriptions)

### 3.2 🔴 GAP: Statement → AI Scoring (Cross-Module Trigger)

**What's missing:** After a financial statement is generated, the system should optionally trigger AI assessments.

**Two implementation approaches:**

#### Approach A — Explicit API Calls (Simpler, Recommended for v1)
The frontend or admin UI explicitly calls the currently available endpoints after the upload completes:
1. `POST /api/v1/analytics/upload` → Returns `TransactionLogSummaryDto` (contains `Id`, `FileName`, `RecordCount`, `ParseStatus`, `BankName`). **Note:** This DTO does **not** include `FinancialStatementId` — that field exists only on `TransactionLogDto`. A future contract change or a new endpoint is needed to surface the statement ID in the upload response.
2. `GET /api/v1/ai/financial-health/{borrowerId}` → Retrieves the borrower's financial health assessment.
3. `GET /api/v1/ai/anomalies/{borrowerId}` → Retrieves anomaly alerts for the borrower. If anomaly detection must be executed on demand first, use the admin route `POST /api/v1/admin/ai/anomalies/run`, then read results via this GET endpoint.
4. `POST /api/v1/ai/credit-score` → Client passes `BorrowerId`, `LoanProductId`, `LoanAmount`, `TenureMonths`, `ProposedEmi`.

#### Approach B — MediatR Domain Events (More Automated)
Publish a `TransactionLogParsedEvent` after statement generation, with subscribers:

```csharp
public record TransactionLogParsedEvent(
    Guid TransactionLogId,
    Guid UserId,
    Guid? BorrowerId,
    int RecordCount
) : INotification;
```

Event handlers:
- `RunAnomalyDetectionOnParsedLogHandler` — auto-runs anomaly detection
- `AssessFinancialHealthOnParsedLogHandler` — auto-runs financial health check

**Recommendation:** Start with Approach A for simplicity and predictability. Add Approach B when automated background processing is needed.

### 3.3 🔴 GAP: AI Assessment → Lending System (Decision Integration)

**What's missing:** `LoanApplication.CreditAssessmentId` is a declared but unused `Guid?` property. The lending review flow does not reference AI assessments.

**Required orchestration:**

1. **When admin requests credit score for an application:**
   - `GetCreditScoreQueryHandler` creates `CreditAssessment`
   - Handler should also set `LoanApplication.CreditAssessmentId = assessment.Id`
   - **Contract gap:** The current `GetCreditScoreQuery` only carries `BorrowerId`, `LoanProductId`, `LoanAmount`, `TenureMonths`, and `ProposedEmi` — it does **not** include a `LoanApplicationId` field. Wiring AI scores into lending therefore requires changes to: (a) the query record/DTO to add an optional `LoanApplicationId`, (b) the `AiController` endpoint or a new admin endpoint to accept it, and (c) the handler logic to link the assessment to the application.

2. **When admin reviews an application:**
   - `ReviewApplicationCommandHandler` should load the linked `CreditAssessment`
   - Surface the AI score in the response DTO
   - Optionally enforce guardrails (e.g., warn if approving a `VeryHigh` risk application)

3. **In the admin application detail view:**
   - `GetAdminApplicationDetailQuery` should join the `CreditAssessment` data
   - Display: VelocityScore, RiskLevel, DefaultProbability, top risk factors

### 3.4 🟡 GAP: Chatbot → Financial Data (Personalized Responses)

**What's missing:** The chatbot has no plugins that access the borrower's real data.

**Required orchestration (plugin-based):**

The chatbot's Semantic Kernel plugins act as an orchestration layer, connecting user queries to backend services:

```
User: "What loans am I eligible for?"
         │
         ▼
   Semantic Kernel (GPT-5.4 Nano)
         │
         ├── Calls EligibilityPlugin.check_eligibility(borrowerId)
         │     └── Internally queries LoanProducts + Borrower profile
         │
         ├── Calls LoanProductPlugin.get_loan_products()
         │     └── Internally queries LoanProduct table
         │
         └── Returns: "Based on your income of ₹75,000 and CIBIL score of 720,
                        you're eligible for Personal Loan (10.5-15%) up to ₹15 lakhs
                        and Education Loan (8.5-12%) up to ₹20 lakhs."
```

See [GAP_04](./GAP_04_AI_CHATBOT_OPENAI.md) for plugin implementation details.

### 3.5 🟡 GAP: Admin Dashboard Orchestration

**File:** `src/VelocityCredit.Application/AI/Queries/GetAiDashboard/GetAiDashboardQueryHandler.cs`

**What's missing:** A dashboard that aggregates data from all modules.

**Required data sources:**

| Metric | Data Source | Current Status |
|--------|-------------|----------------|
| Recent uploads & parse status | `TransactionLogs` table | ❌ Not queried |
| Financial statement count | `FinancialStatements` table | ❌ Not queried |
| Credit assessments today | `CreditAssessments` table (already queried by `DashboardAggregationService`) | ⚠️ Partially available |
| High-risk applications | `CreditAssessments` where `RiskLevel = High/VeryHigh` | ⚠️ Available in `DashboardAggregationService` |
| Active anomaly alerts | `AnomalyAlerts` table | ❌ Not queried |
| Chatbot conversations today | `ChatConversations` table | ❌ Not queried |
| Model inference metrics | `AiMetrics` telemetry | ❌ Not integrated |

**Note:** `DashboardAggregationService` (`src/VelocityCredit.Infrastructure/Services/DashboardAggregationService.cs`) already computes some of these metrics (AI predictions today, high-risk count) for the admin dashboard. The AI dashboard handler should leverage this service rather than duplicating queries.

---

## 4. Recommended Orchestration Architecture

### Pattern: MediatR Command Handler as Orchestrator

The existing codebase uses MediatR extensively. The recommended approach is to use **command handlers as pipeline orchestrators** rather than introducing a separate orchestration framework.

```
┌───────────────────────────────────────────────────────────────┐
│                    MediatR Pipeline                            │
│                                                               │
│  Request ──► ValidationBehavior ──► TransactionBehavior ──►   │
│              PerformanceBehavior ──► Handler (Orchestrator)    │
│                                                               │
│  The Handler coordinates multiple services in sequence:       │
│    service1.DoStep1()                                         │
│    service2.DoStep2(step1Result)                             │
│    service3.DoStep3(step2Result)                             │
│    unitOfWork.SaveChangesAsync()                             │
│                                                               │
│  All within a single DB transaction (ITransactionalCommand)   │
└───────────────────────────────────────────────────────────────┘
```

### Why Not a Dedicated Orchestration Framework?

| Option | Pros | Cons | Recommendation |
|--------|------|------|----------------|
| MediatR handlers | Already in use, simple, testable | Synchronous, in-process only | ✅ **Use for v1** |
| MassTransit Saga | Distributed, retry, compensation | Adds infrastructure complexity | ❌ Overkill for current scale |
| Temporal.io / Durable Task | Long-running workflows, fault tolerance | Major infrastructure addition | ❌ Future consideration |
| Domain Events (MediatR `INotification`) | Decoupled, event-driven | Can be harder to debug flow | 🟡 Add selectively for async triggers |

---

## 5. Implementation Roadmap

### Phase 1 — Wire the Core Pipeline with GPT Categorization (P0)
1. Implement `ITransactionCategorizationAiService` + `OpenAiTransactionCategorizationService`
2. Implement `UploadTransactionLogCommandHandler` as the upload orchestrator (with GPT categorization as primary, keyword engine as fallback)
3. Add expanded 30-category taxonomy as a configuration constant
4. Update `FinancialStatementGenerator` with new structured breakdown fields (essential/discretionary/debt service)
5. Link `CreditAssessment` to `LoanApplication` in `GetCreditScoreQueryHandler`
6. Surface AI assessment in admin application detail view

### Phase 2 — Add Cross-Module Triggers (P1)
7. Implement `LoanProductPlugin` and `EligibilityPlugin` for chatbot
8. Implement real AI dashboard metrics (reuse `DashboardAggregationService` pattern)
9. Add auto-regeneration of financial statement after category override
10. Update keyword-based `TransactionCategorizationEngine` to support 30 categories (for fallback consistency)

### Phase 3 — Event-Driven Automation (P2)
11. Publish `TransactionLogParsedEvent` after upload pipeline completes
12. Add event handlers for auto-triggering anomaly detection and financial health assessment
13. Implement `FinancialSummaryPlugin` and `CreditScorePlugin` for chatbot (leveraging expanded category data)
14. Add conversation history → financial context for personalized chatbot responses

---

## 6. Test Coverage Gaps for Orchestration

| Test | Status | Priority |
|------|--------|----------|
| Upload pipeline: file → parse → GPT categorize → recurrence → statement | ❌ Missing | 🔴 P0 |
| Upload pipeline: GPT categorization failure → keyword fallback → statement | ❌ Missing | 🔴 P0 |
| Credit score → application linkage | ❌ Missing | 🔴 P0 |
| Admin review with AI assessment visible | ❌ Missing | 🟡 P1 |
| Chatbot + LoanProductPlugin integration | ❌ Missing | 🟡 P1 |
| End-to-end: upload → GPT categorize → statement → AI score → loan decision | ❌ Missing | 🟡 P1 |
| Domain event publication and handling | ❌ Missing | 🟢 P2 |
