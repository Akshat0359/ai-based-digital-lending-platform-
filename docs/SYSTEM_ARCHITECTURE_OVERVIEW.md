# Velocity Credit — System Architecture Overview


---

## High-Level Architecture

Velocity Credit uses an **orchestration-based design** where `.NET Aspire` connects all modules through a single entry point. Each module communicates through the Application layer's CQRS pipeline, keeping business logic clean and testable.

```
┌──────────────────────────────────────────────────────┐
│              VelocityCredit.AppHost (.NET Aspire)              │
│              (Orchestration Layer)                    │
└───┬──────────────────┬────────────────┬──────────────┘
    │                  │                │
    ▼                  ▼                ▼
┌────────┐       ┌──────────┐    ┌──────────┐
│VelocityCredit.  │       │VelocityCredit.    │    │VelocityCredit.    │
│Api     │       │AdminApi  │    │Web       │
│        │       │          │    │(Blazor)  │
└───┬────┘       └────┬─────┘    └──────────┘
    │                 │
    └────────┬────────┘
             ▼
┌──────────────────────────────┐
│     VelocityCredit.Application        │
│   (CQRS / MediatR pipeline)  │
│  ┌────────────────────────┐  │
│  │  Lending Module        │  │
│  │  Log Analyzer Module   │  │
│  │  Payment Module        │  │
│  │  AI Module 🔮          │  │
│  └────────────────────────┘  │
└──────────────┬───────────────┘
               ▼
┌──────────────────────────────┐
│       VelocityCredit.Domain           │
│  (Entities, Business Logic)  │
│  Zero external dependencies  │
└──────────────┬───────────────┘
               ▼
┌──────────────────────────────┐
│    VelocityCredit.Infrastructure      │
│  EF Core · SQL Server        │
│  ┌────────────────────────┐  │
│  │  Razorpay SDK (📋)     │  │
│  │  File Storage          │  │
│  │  AI Service Client 🔮  │  │
│  └────────────────────────┘  │
└──────────────────────────────┘
         │                │
         ▼                ▼
   ┌──────────┐    ┌────────────┐
   │SQL Server│    │  Razorpay  │
   │(Aspire)  │    │  API 📋    │
   └──────────┘    └────────────┘
                         │
                   ┌─────▼──────┐
                   │ AI Service │
                   │ 🔮 Future  │
                   └────────────┘
```

---

## Module Architecture

### Lending Module

Handles the complete loan lifecycle from application to closure.

```
Domain Entities:
  LoanProduct, LoanApplication, Loan, Borrower,
  EMI, Payment, Document, Guarantor

Application (CQRS):
  Commands: CreateLoanApplicationCommand, ApproveLoanCommand,
            DisburseLoanCommand, RecordEmiPaymentCommand
  Queries:  GetLoanByIdQuery, GetLoansByUserQuery,
            GetRepaymentScheduleQuery, GetLoanStatusQuery

API Endpoints (planned):
  POST /api/v1/loans/apply
  GET  /api/v1/loans/{id}
  GET  /api/v1/loans/{id}/schedule
  GET  /api/v1/my-loans
  POST /api/v1/admin/loans/{id}/approve
  POST /api/v1/admin/loans/{id}/reject
```

**Status flow:**
```
Draft → Submitted → Under Review → AI Analysis 🔮 → Approved/Rejected → Disbursed → Active → Closed
```

---

### Log Analyzer Module

Transforms raw transaction data (CSV / XLS / PDF bank statements) into structured financial insights.

```
Upload Service:
  - Accepts CSV, XLS, XLSX, PDF
  - Libraries: CsvHelper, EPPlus, PdfPig
  - Stores raw file in Azure Blob / local storage

Parsing Pipeline (Application layer):
  1. File type detection
  2. Row extraction (format-specific parsers)
  3. Normalization → TransactionRecord (Date, Description, Amount, Type)
  4. Category tagging (rule-based: regex + keyword matching)
  5. Aggregation → FinancialStatement

Output (SmartFinancialStatement):
  - IncomeBreakdown (sources, amounts, trends)
  - ExpenseBreakdown (categories, amounts, month-over-month)
  - SavingsAnalysis (rate, trend, recommendations)
  - Transactions (filterable, sortable data grid)
```

> Transaction categorisation starts rule-based and can evolve to AI-powered classification once Phase 4 is underway.

---

### Payment Module (Razorpay) ✅ Implemented (Phases 01-04)

Handles all financial transactions between borrowers and the platform.

```
Frontend (Blazor):
  - Razorpay Checkout JS loaded as a popup overlay (NOT a redirect)
  - Pre-filled with EMI amount, user email, phone
  - On success/failure, callback posts to backend

Backend (VelocityCredit.Infrastructure → VelocityCredit.Api):
  - POST /api/v1/payments/initiate  → creates Razorpay order
  - POST /api/v1/payments/webhook   → verifies Razorpay signature, updates EMI status
  - GET  /api/v1/payments/history   → paginated payment history

Razorpay Features Used:
  - Standard Checkout  → EMI payments
  - Subscriptions API  → Auto-debit mandates
  - Routes / Fund Transfer → Loan disbursement
  - Refunds API        → Admin-initiated refunds
  - Invoices           → Auto-generated PDF receipts
```

**Webhook security**: All webhook events are verified using Razorpay's HMAC-SHA256 signature before processing. The webhook controller additionally enforces a configurable body-size cap (`Razorpay:MaxWebhookBodyBytes`, default 64 KB) before HMAC verification (Phase 04 §27.2).

**Cross-cutting controls (Phase 04):**
- **Logging redaction** — `RazorpayLogRedactor` strips secrets/PII from all
  log output (`KeySecret`, `WebhookSecret`, `Authorization`, `card`, `vpa`,
  `bank_account`).
- **4-eyes refund control** — refunds at/above
  `Razorpay:RefundDualApprovalThresholdRupees` (default ₹50,000) require a
  second approver distinct from the initiator.
- **Distributed tracing** — `ActivitySource("VelocityCredit.Razorpay")`
  emits `webhook.dispatch`, `webhook.persist`,
  `webhook.handle.{event_type}`, and `razorpay.api.{METHOD} {endpoint}`
  spans.
- **Health checks** — `/health/razorpay` exposes Mode/key-prefix
  consistency + cached upstream API ping (default 30 s cache).
- **Admin rate limiting** — per-admin token-bucket on the Admin API
  (default 120 req/min, burst 30).

For the full lifecycle and design rationale see the phase plans under
[`docs/PhasePlans/RazorpayCompletion/`](PhasePlans/RazorpayCompletion/),
particularly
[`04-CROSS_CUTTING_CONCERNS.md`](PhasePlans/RazorpayCompletion/04-CROSS_CUTTING_CONCERNS.md).

---

### AI Module 🔮 Future (Not Yet Designed)

> The exact implementation is TBD. The approaches below are suggestions, not finalised plans.

```
Planned Sub-modules:
  ├── Credit Scoring Engine
  │     Input: Borrower profile + financial statement + CIBIL score
  │     Output: VelocityCredit score (0-1000), risk factors, improvement tips
  │     Approach: ML.NET model OR Azure AI / external API
  │
  ├── Loan Recommendation Engine
  │     Input: Financial analysis output
  │     Output: Recommended products, approval probability
  │     Approach: Rule-based initially → ML model later
  │
  ├── AI Chatbot
  │     Interface: Floating widget (all pages) + full page /ai/chat
  │     Capabilities: FAQ, loan status, payment queries, financial tips
  │     Requires: API key (OpenAI / Azure OpenAI)
  │     Approach: Semantic Kernel SDK for orchestration + tool calling
  │
  └── Financial Insights Generator
        Input: Transaction history + financial statements
        Output: Proactive insights feed
        Approach: Anomaly detection (ML.NET) + trend analysis
```

---

## Data Flow

### User Loan Application Flow

```
User (Browser)
  → Blazor WebAssembly (VelocityCredit.Web)
    → VelocityCredit.ApiClient (typed HTTP client)
      → VelocityCredit.Api (REST endpoint)
        → MediatR pipeline (VelocityCredit.Application)
          → Domain validation (VelocityCredit.Domain)
            → Repository (VelocityCredit.Infrastructure)
              → SQL Server
```

### Payment Flow

```
User clicks "Pay Now"
  → Blazor loads Razorpay Checkout JS
    → User completes payment in Razorpay popup
      → Razorpay calls webhook → VelocityCredit.Api /payments/webhook
        → Verify HMAC signature
          → MediatR → RecordEmiPaymentCommand
            → Update EMI status in SQL Server
              → Send confirmation notification
```

### Log Analyzer Flow

```
User uploads CSV/XLS/PDF
  → VelocityCredit.Api (multipart upload endpoint)
    → Store raw file
      → Parse → normalize → categorize (Application layer)
        → Aggregate into FinancialStatement
          → Store TransactionLog + FinancialStatement in SQL Server
            → Return to Blazor for display
```

---

## Database Schema (Planned Entities)

### Existing (Foundation)

```sql
Users         (Id, UserName, Email, PasswordHash, Roles, ...)
```

### Phase 2 — Core Lending

```sql
LoanProducts          (Id, Type, Name, InterestRate, MinAmount, MaxAmount, ...)
Borrowers             (Id, UserId, PanNumber, CibilScore, EmploymentType, ...)
LoanApplications      (Id, BorrowerId, LoanProductId, RequestedAmount, Status, SubmittedAt, ...)
Loans                 (Id, ApplicationId, DisbursedAmount, Status, ClosedAt, ...)
EMIs                  (Id, LoanId, DueDate, Amount, Principal, Interest, Status, ...)
Documents             (Id, OwnerId, Type, FileName, StoragePath, VerifiedAt, ...)
Guarantors            (Id, ApplicationId, Name, Relationship, ...)
```

### Phase 3 — Payments & Analytics

```sql
Payments              (Id, EMIId, RazorpayPaymentId, Amount, PaidAt, Status, ...)
PaymentTransactions   (Id, PaymentId, RawWebhookPayload, ProcessedAt, ...)
TransactionLogs       (Id, UserId, FileName, UploadedAt, ParsedStatus, ...)
TransactionRecords    (Id, LogId, Date, Description, Amount, Category, Type, ...)
FinancialStatements   (Id, LogId, GeneratedAt, TotalIncome, TotalExpenses, Savings, ...)
```

### Phase 4 — AI 🔮

```sql
CreditAssessments     (Id, ApplicationId, Score, RiskLevel, Factors, GeneratedAt, ...)
AIInsights            (Id, UserId, InsightType, Content, GeneratedAt, IsRead, ...)
ChatSessions          (Id, UserId, StartedAt, ...)
ChatMessages          (Id, SessionId, Role, Content, Timestamp, ...)
```

---

## Aspire Service Configuration

```csharp
// src/VelocityCredit.AppHost/Program.cs (illustrative — planned additions)
var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql")
                 .AddDatabase("velocitycreditdb");

var api = builder.AddProject<Projects.VelocityCredit_Api>("api")
                 .WithReference(sql);

var adminApi = builder.AddProject<Projects.VelocityCredit_AdminApi>("admin-api")
                      .WithReference(sql);

var web = builder.AddProject<Projects.VelocityCredit_Web>("web")
                 .WithReference(api);

// Planned: AI microservice reference
// var aiService = builder.AddProject<Projects.VelocityCredit_AI>("ai-service");
// api.WithReference(aiService);

builder.Build().Run();
```

---

## Security Considerations

| Concern | Approach |
|---------|---------|
| Authentication | JWT Bearer tokens (RS256 or HS256) |
| Authorisation | Role-based (User, Manager, Administrator) + resource-level checks |
| Razorpay Webhooks | HMAC-SHA256 signature verification on every webhook event |
| Document Storage | Signed URLs with expiry for secure document access |
| AI API Keys | Stored in .NET User Secrets / Azure Key Vault — never in source code |
| Concurrency | SQL Server `rowversion` for optimistic concurrency on all mutable entities |
| Sensitive PII | PAN, Aadhaar stored encrypted at rest |

---

## Related Documentation

- [Project Roadmap](PROJECT_ROADMAP.md) — 6-phase delivery plan
- [Frontend Screens Map](FRONTEND_SCREENS_MAP.md) — All 48 planned screens
- [Architecture Guide](ARCHITECTURE.md) — Clean Architecture foundation patterns
- [Development Guide](DEVELOPMENT_GUIDE.md) — How to add new features
- [Authentication Guide](AUTHENTICATION_GUIDE.md) — JWT and security implementation
- [Database Guide](DATABASE_GUIDE.md) — Migrations, seeding, concurrency control

---

**Last Updated**: 2026-04-12  
**Maintained by**: Velocity Credit Development Team
