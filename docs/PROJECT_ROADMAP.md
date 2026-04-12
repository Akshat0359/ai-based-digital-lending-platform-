# Velocity Credit — Project Roadmap


---

## Overview

Velocity Credit is a complete digital lending platform built on .NET Clean Architecture. The system manages the full lending lifecycle:

1. **User onboarding** — registration, email verification, KYC document collection
2. **Credit assessment** — log analyzer parses bank statements into smart financial statements; AI (🔮 Future) generates credit scores
3. **Loan origination** — multi-step application wizard, document upload, admin review & approval
4. **Disbursement & repayment** — Razorpay integration for fund transfer and EMI collection
5. **Ongoing engagement** — dashboard with financial insights, AI chatbot (🔮 Future), notifications

This roadmap is organised into **6 phases**, progressing from the existing foundation to a fully operational lending system with AI capabilities.

---

## Phase 1: Foundation ✅ (Complete)

The existing codebase provides a production-grade architectural foundation that all subsequent phases build upon.

### What's Already Built

| Layer | Project | What It Does |
|-------|---------|-------------|
| Orchestration | `VelocityCredit.AppHost` | .NET Aspire host — one-command startup, SQL Server container, OpenTelemetry, health checks |
| Shared Config | `VelocityCredit.ServiceDefaults` | Aspire defaults — resilience, service discovery, telemetry configuration |
| Domain | `VelocityCredit.Domain` | Base entity, audit fields (`CreatedBy`, `ModifiedAt`), `RowVersion` for concurrency, soft delete (`IsDeleted`) |
| Application | `VelocityCredit.Application` | MediatR pipeline, CQRS handlers (Commands + Queries), validation behaviours |
| Infrastructure | `VelocityCredit.Infrastructure` | EF Core 9 DbContext, generic repository, SQL Server migrations, interceptors for audit/soft-delete |
| API | `VelocityCredit.Api` | ASP.NET Core REST API — auth endpoints, product CRUD, Scalar (OpenAPI) docs |
| Admin API | `VelocityCredit.AdminApi` | Separate API for administrative operations |
| Contracts | `VelocityCredit.Contracts` | Shared DTOs, request/response models, `ApiResponse<T>` wrapper |
| HTTP Client | `VelocityCredit.ApiClient` | Typed HttpClient with authentication, pagination, error handling |
| UI Components | `VelocityCredit.Ui` | Shared Blazor components (MudBlazor): Login, Register, Products pages |
| Frontend | `VelocityCredit.Web` | Blazor WebAssembly host — routes, auth state provider, layout |
| Shared Kernel | `VelocityCredit.SharedKernel` | Cross-cutting concerns |

### Existing UI Pages

| Page | Route | Functionality |
|------|-------|--------------|
| `Index.razor` | `/` | Landing page |
| `Login.razor` | `/login` | Email/password authentication → JWT token |
| `Register.razor` | `/register` | User registration (username, email, password) |
| `Products.razor` | `/products` | Product listing with search — protected route |
| `Counter.razor` | `/counter` | Blazor demo page |
| `FetchData.razor` | `/fetchdata` | Weather data demo page |

### Architectural Patterns in Place

- **Clean Architecture** — strict dependency inversion (Domain has zero dependencies)
- **CQRS** — separate Command and Query handlers via MediatR
- **Repository Pattern** — `IRepository<T>` abstraction over EF Core
- **Result Pattern** — explicit `Result<T>` for success/failure instead of exceptions
- **Optimistic Concurrency** — SQL Server `rowversion` column on all entities
- **Soft Delete** — `IsDeleted` flag with query filters, preserving data history
- **Audit Tracking** — automatic `CreatedBy`, `CreatedAt`, `ModifiedBy`, `ModifiedAt` via EF interceptors

### Test Infrastructure

| Project | Coverage |
|---------|----------|
| `VelocityCredit.UnitTests` | Domain logic, Application handlers (Moq, FluentAssertions, AutoFixture) |
| `VelocityCredit.IntegrationTests` | Full API request/response cycle (WebApplicationFactory, Testcontainers SQL Server, Respawn) |
| `VelocityCredit.ApiClient.Tests` | Typed HTTP client behaviour (MockHttp) |
| `VelocityCredit.Ui.Tests` | Blazor component accessibility (bUnit, WCAG 2.1) |

> Run `dotnet test` from the solution root to execute all tests.

---

## Phase 2: Core Lending System 🔨 (Next — High Priority)

This phase transforms the generic CRUD foundation into a purpose-built lending platform. It is the **largest and most critical phase**.

### 2.1 Domain Model

New entities to add to `VelocityCredit.Domain`:

```
Borrower (1:1 with User)
├── UserId, PanNumber, AadhaarNumber, DateOfBirth
├── EmploymentType (Salaried | SelfEmployed | Business | Student)
├── MonthlyIncome, CibilScore
└── KycStatus (Pending | Submitted | Verified | Rejected)

LoanProduct
├── Name, Type (Personal | Business | Education | Emergency)
├── InterestRate (annual %), ProcessingFeePercent
├── MinAmount, MaxAmount, MinTenureMonths, MaxTenureMonths
├── RequiredDocuments (list of DocumentType)
└── IsActive, Description, EligibilityCriteria

LoanApplication
├── BorrowerId → Borrower, LoanProductId → LoanProduct
├── RequestedAmount, RequestedTenureMonths
├── Status (Draft | Submitted | UnderReview | Approved | Rejected | Cancelled)
├── SubmittedAt, ReviewedBy, ReviewedAt, ReviewNotes
├── CreditAssessmentId → CreditAssessment (🔮 nullable)
└── Guarantors (collection)

Loan (created after approval + disbursement)
├── ApplicationId → LoanApplication
├── PrincipalAmount, InterestRate, TenureMonths
├── DisbursedAmount, DisbursedAt, DisbursementTransactionId
├── Status (PendingDisbursement | Active | Closed | DefaultedNPA | WrittenOff)
├── ClosedAt, ClosureType (FullPayment | Foreclosure | WriteOff)
└── EMIs (collection), Payments (collection)

EMI
├── LoanId → Loan
├── InstallmentNumber, DueDate
├── TotalAmount, PrincipalComponent, InterestComponent
├── Status (Upcoming | Due | Overdue | Paid | PartiallyPaid)
├── PaidAmount, PaidAt, LateFee
└── RemainingBalance (after this EMI)

Document
├── OwnerId (UserId or ApplicationId), OwnerType
├── DocumentType (PanCard | Aadhaar | SalarySlip | BankStatement | AddressProof | Photo)
├── FileName, ContentType, StoragePath, FileSizeBytes
├── VerificationStatus (Pending | Verified | Rejected)
└── VerifiedBy, VerifiedAt, RejectionReason

Guarantor
├── LoanApplicationId → LoanApplication
├── Name, Relationship, Phone, Email
├── EmploymentType, MonthlyIncome
└── DocumentId → Document (optional ID proof)
```

**Value Objects & Enums:**
- `Money` (Amount + Currency) — for consistent financial calculations
- `LoanStatus`, `ApplicationStatus`, `PaymentStatus`, `EmiBucket`, `EmploymentType`, `DocumentType`, `KycStatus`

**Domain Rules (enforced in entity methods):**
- Requested amount must be within LoanProduct's min/max range
- Tenure must be within product's tenure bounds
- Application status transitions are validated (e.g., can't go from `Rejected` → `Approved`)
- EMI schedule is generated using reducing-balance method on loan creation
- Late fee calculated as: `overdueDays × dailyPenaltyRate × outstandingAmount`
- Only `Approved` applications can be disbursed

### 2.2 Application Layer (CQRS Handlers)

**Commands (write operations):**

| Command | Description | Validation |
|---------|-------------|------------|
| `CreateLoanApplicationCommand` | Start a new application (creates in Draft status) | Borrower must have completed KYC |
| `UpdateApplicationStepCommand` | Save a wizard step (personal/financial/documents) | Step-specific field validation |
| `SubmitLoanApplicationCommand` | Move from Draft → Submitted | All required fields filled, documents uploaded |
| `ReviewLoanApplicationCommand` | Admin: move to Approved or Rejected | Reviewer must have Manager/Admin role |
| `DisburseLoanCommand` | Create Loan + EMI schedule from approved application | Application must be Approved, Razorpay order created |
| `RecordEmiPaymentCommand` | Mark EMI as paid after Razorpay webhook | Valid payment ID, amount matches EMI |
| `UploadDocumentCommand` | Store a document against user or application | File size ≤ 5 MB, allowed content types |
| `UpdateBorrowerProfileCommand` | Update borrower details / KYC data | PAN format validation, Aadhaar checksum |
| `ForeCloseLoanCommand` | Early loan closure | Calculate pre-payment penalty, remaining principal |

**Queries (read operations):**

| Query | Description | Access |
|-------|-------------|--------|
| `GetLoanProductsQuery` | List active loan products with eligibility filters | Public (pre-login) |
| `GetLoanApplicationByIdQuery` | Application details with documents | Owner or Admin |
| `GetMyApplicationsQuery` | List user's applications (filtered by status) | Owner |
| `GetLoanByIdQuery` | Loan details + EMI schedule + payment history | Owner or Admin |
| `GetMyLoansQuery` | List user's active/closed loans | Owner |
| `GetRepaymentScheduleQuery` | Full EMI table for a loan | Owner or Admin |
| `GetLoanStatusTimelineQuery` | Status change history | Owner |
| `CalculateEmiQuery` | EMI calculation (amount, tenure, rate → monthly EMI, total interest) | Public |
| `GetAdminApplicationQueueQuery` | Paginated pending applications for review | Admin only |

**MediatR Pipeline Behaviours:**
- `ValidationBehaviour` — FluentValidation on all commands
- `LoggingBehaviour` — log command name, execution time
- `TransactionBehaviour` — wrap multi-step commands in DB transactions

### 2.3 API Endpoints (Planned)

```
Authentication (extend existing):
  POST  /api/v1/auth/forgot-password
  POST  /api/v1/auth/reset-password
  POST  /api/v1/auth/verify-email/{token}

Borrower Profile:
  GET   /api/v1/borrower/profile
  PUT   /api/v1/borrower/profile
  POST  /api/v1/borrower/kyc

Loan Products:
  GET   /api/v1/loan-products              (list, public)
  GET   /api/v1/loan-products/{id}         (detail)
  GET   /api/v1/loan-products/calculator   (EMI calculation)

Loan Applications:
  POST  /api/v1/applications               (create draft)
  PUT   /api/v1/applications/{id}/step/{n} (save wizard step)
  POST  /api/v1/applications/{id}/submit
  GET   /api/v1/applications/{id}
  GET   /api/v1/applications/my

Loans:
  GET   /api/v1/loans/my
  GET   /api/v1/loans/{id}
  GET   /api/v1/loans/{id}/schedule
  GET   /api/v1/loans/{id}/timeline
  POST  /api/v1/loans/{id}/foreclose

Documents:
  POST  /api/v1/documents/upload           (multipart)
  GET   /api/v1/documents/{id}/download    (signed URL)
  GET   /api/v1/documents/my

Admin (via VelocityCredit.AdminApi):
  GET   /api/v1/admin/applications         (queue with filters)
  GET   /api/v1/admin/applications/{id}    (full review view)
  POST  /api/v1/admin/applications/{id}/approve
  POST  /api/v1/admin/applications/{id}/reject
  POST  /api/v1/admin/loans/{id}/disburse
  GET   /api/v1/admin/users
  GET   /api/v1/admin/dashboard/stats
```

### 2.4 Frontend Screens (21 screens)

**Authentication enhancements (6 screens):**
- Enhance existing `Login.razor` with "Forgot Password" link
- Enhance existing `Register.razor` with email verification step
- New: Forgot Password, Reset Password, Email Verification, KYC Onboarding wizard

**Dashboard (2 screens):**
- Dashboard Home — card layout with Credit Score gauge, Active Loans, Next EMI, Financial Summary
- Notifications Centre — grouped, read/unread states

**Loan Application (7 screens):**
- Loan Products Catalogue → Calculator → 4-step wizard (Personal → Financial → Documents → Review) → Success
- Multi-step wizard with MudStepper, progress tracking, back/forward navigation, auto-save per step

**Loan Management (4 screens):**
- My Loans (tabs: Active/Pending/Closed) → Loan Detail (accordion sections) → Repayment Schedule → Application Tracker timeline

**Key UX patterns:**
- MudBlazor `MudStepper` for wizard flow
- `MudDataGrid` for loan lists and EMI schedules
- `MudTimeline` for application status tracking
- `MudFileUpload` for drag-and-drop document upload
- `MudAlert` for validation errors
- Skeleton loaders during async data fetch

### 2.5 Database Migrations

```bash
# After adding domain entities and EF configurations:
cd src/VelocityCredit.Infrastructure
dotnet ef migrations add AddLendingEntities
dotnet ef migrations add SeedLoanProducts    # seed Personal, Business, Education, Emergency products
dotnet ef database update
```

**EF Configuration notes:**
- All money columns use `decimal(18,2)` precision
- Indexes on: `LoanApplication.BorrowerId`, `LoanApplication.Status`, `Loan.Status`, `EMI.DueDate`, `EMI.Status`
- Composite unique: `EMI(LoanId, InstallmentNumber)`
- Cascade delete: `LoanApplication` → `Guarantors`, `Documents`; `Loan` → `EMIs`
- Soft delete query filter applied to all lending entities

### 2.6 Testing Plan for Phase 2

| Test Type | What to Test | Example |
|-----------|-------------|---------|
| Unit | EMI calculation (reducing balance formula) | Given ₹100,000 at 12% for 12 months → EMI = ₹8,884.88 |
| Unit | Application status transitions | `Submitted → Approved` ✅, `Rejected → Approved` ❌ |
| Unit | Domain rules (amount/tenure bounds, KYC required) | Application with amount > product max → validation error |
| Integration | Full application flow: create → submit → approve → disburse | POST → status 201, GET → correct state |
| Integration | Auth: forgot/reset password flow | POST forgot → email sent, POST reset → password changed |
| API Client | `LoansApiClient.GetMyLoansAsync()` | Returns `PagedResult<LoanDto>`, handles 401/404 |
| UI | Loan wizard — step navigation, validation display | All steps render without WCAG violations |

---

## Phase 3: Payments & Financial Analysis 🟡 (Planned)

### 3.1 Razorpay Integration

**Architecture:**

```
┌─────────────────┐     ┌────────────────────┐     ┌──────────────────┐
│  Blazor Client   │     │  Razorpay Checkout  │     │  VelocityCredit.Api       │
│  (Pay EMI page)  │────▶│  JS SDK (popup)     │────▶│  /payments/      │
└─────────────────┘     └────────────────────┘     │  webhook         │
                                                    └────────┬─────────┘
                                                             │
                                                    ┌────────▼─────────┐
                                                    │ Verify HMAC sig  │
                                                    │ Update EMI status│
                                                    │ Send notification│
                                                    └──────────────────┘
```

**Backend Implementation (`VelocityCredit.Infrastructure`):**

| Service | Responsibility |
|---------|---------------|
| `IRazorpayService` | Create orders, verify signatures, fetch payment details |
| `RazorpayService` | Wraps Razorpay .NET SDK — injected via DI |
| `RazorpayWebhookHandler` | Validates `X-Razorpay-Signature` header using HMAC-SHA256, processes `payment.captured`, `payment.failed`, `subscription.charged` events |
| `DisbursementService` | Razorpay Routes API for loan fund transfer to borrower's bank account |

**API Endpoints:**

```
POST /api/v1/payments/create-order       → Razorpay order_id for checkout
POST /api/v1/payments/verify             → Client-side verification callback
POST /api/v1/payments/webhook            → Server-side Razorpay webhook (no auth - signature verified)
GET  /api/v1/payments/history            → Paginated payment history
GET  /api/v1/payments/methods            → Saved payment methods
POST /api/v1/payments/auto-debit/setup   → Create Razorpay subscription
DELETE /api/v1/payments/auto-debit/{id}  → Cancel subscription
GET  /api/v1/payments/disbursement/{loanId} → Disbursement transfer status
```

**Configuration:**
```json
// appsettings.json (keys stored in User Secrets / Key Vault in production)
{
  "Razorpay": {
    "KeyId": "rzp_test_...",
    "KeySecret": "...",
    "WebhookSecret": "..."
  }
}
```

**Frontend (7 screens):**
- Pay EMI — pre-filled amount, Razorpay Checkout JS popup overlay
- Payment Methods — saved cards/UPI, set default, delete
- Payment History — filterable data grid with receipt download
- Payment Success / Payment Failed — confirmation pages
- Auto-Debit Setup — e-mandate authorization via Razorpay Subscriptions
- Disbursement Status — transfer status with UTR tracking

### 3.2 Log Analyzer & Smart Financial Statement

**Purpose:** Parse uploaded bank statements (CSV, XLS, PDF) into structured transaction data, then generate financial insights (income sources, expense categories, savings rate) used for credit assessment.

**Parsing Pipeline:**

```
Upload (multipart POST)
  ↓
File Type Detection (extension + MIME type)
  ↓
┌───────────────┬────────────────┬────────────────┐
│ CSV Parser    │ XLS Parser     │ PDF Parser     │
│ (CsvHelper)   │ (EPPlus)       │ (PdfPig)       │
└───────┬───────┴───────┬────────┴───────┬────────┘
        │               │               │
        └───────────────┼───────────────┘
                        ↓
              Normalize → TransactionRecord
              (Date, Description, Amount, Type:Credit/Debit)
                        ↓
              Categorize (rule-based engine)
              ┌─────────────────────────────────┐
              │ Salary    — "salary", "payroll"  │
              │ Rent      — "rent", "housing"    │
              │ EMI       — "emi", "loan"        │
              │ Groceries — "swiggy", "bigbasket"│
              │ Utilities — "electricity", "gas" │
              │ Transfer  — "neft", "imps", "upi"│
              │ Other     — fallback             │
              └─────────────────────────────────┘
                        ↓
              Aggregate → FinancialStatement
              ├── Total Income, Total Expenses, Net Savings
              ├── Income Breakdown (by source)
              ├── Expense Breakdown (by category)
              ├── Monthly Trends (time series)
              └── Savings Rate (savings / income × 100)
```

**Domain Entities:**

```
TransactionLog
├── UserId, FileName, ContentType, StoragePath
├── UploadedAt, ParsedAt, ParseStatus (Pending | Parsed | Failed)
└── RecordCount, ParseErrors (JSON)

TransactionRecord
├── LogId → TransactionLog
├── TransactionDate, Description, Amount
├── Type (Credit | Debit)
├── Category, SubCategory
└── IsRecurring (detected pattern)

FinancialStatement
├── LogId → TransactionLog, UserId
├── PeriodStart, PeriodEnd
├── TotalIncome, TotalExpenses, NetSavings, SavingsRate
├── IncomeBreakdown (JSON), ExpenseBreakdown (JSON)
├── MonthlyTrends (JSON)
└── GeneratedAt
```

**Libraries:**

| Library | Purpose | License |
|---------|---------|---------|
| CsvHelper | CSV parsing with header mapping | Apache 2.0 / MS-PL |
| EPPlus | XLS/XLSX reading (column mapping) | Polyform Non-Commercial (free for non-commercial; commercial license available) |
| PdfPig | PDF text extraction (table detection) | Apache 2.0 |

> **Note on EPPlus licensing:** EPPlus 5+ uses the Polyform Non-Commercial license for free use. For commercial deployment, either purchase an EPPlus commercial license or evaluate alternatives like ClosedXML (MIT) for XLS/XLSX parsing.

**Frontend (6 screens):**
- Upload Transaction Log — drag-and-drop, format badges, progress bar, sample file download
- Transaction Viewer — data grid with category filter, search, export
- Smart Financial Statement — income pie chart, expense bar chart, monthly trend line, savings gauge
- Income Analysis — sources, trends, stability score
- Expense Analysis — categories, month-over-month comparison
- Savings Analysis — rate, trend, actionable recommendations

### 3.3 Testing Plan for Phase 3

| Test Type | What to Test |
|-----------|-------------|
| Unit | Razorpay signature verification (known test vectors from Razorpay docs) |
| Unit | EMI payment matching (amount validation, idempotency) |
| Unit | CSV parsing — various bank statement formats, edge cases (empty rows, missing columns) |
| Unit | Transaction categorisation — keyword matching accuracy |
| Unit | Financial statement aggregation — income/expense/savings calculation |
| Integration | Full payment flow: create order → webhook callback → EMI marked paid |
| Integration | File upload → parse → retrieve financial statement |
| API Client | `PaymentsApiClient`, `AnalyticsApiClient` methods |
| UI | Upload drag-and-drop, financial charts rendering |

---

## Phase 4: AI Features 🔮 (Future — Not Yet Designed)

> **All items in this phase are exploratory.** Implementation approaches are suggested but not finalised. The AI module has NOT been fully designed yet.

### 4.1 AI Credit Assessment

**Goal:** Generate a creditworthiness score from borrower profile + financial statement data, surfacing risk factors and improvement suggestions.

**Input data:**
- Borrower profile (employment type, monthly income, existing obligations)
- Financial statement (from Log Analyzer — income stability, expense patterns, savings rate)
- CIBIL score (if available — may require third-party API)
- Loan application details (amount, tenure, purpose)

**Output:**
- VelocityCredit Score (0–1000 scale)
- Risk level (Low / Medium / High / Very High)
- Top risk factors (e.g., "High debt-to-income ratio", "Irregular income pattern")
- Improvement suggestions (e.g., "Reduce monthly EMI obligations by ₹5,000")
- Approval probability percentage

**Possible implementation approaches:**
1. **ML.NET (in-process)** — Train a binary classification model on historical loan data. Pros: no external dependency, fast inference. Cons: requires labelled training data.
2. **Azure Machine Learning** — Hosted model with REST endpoint. Pros: scalable, AutoML for model selection. Cons: Azure dependency, cost.
3. **External Credit API** (CRIF, Experian, TransUnion CIBIL) — Get bureau score directly. Pros: industry-standard scores. Cons: per-query cost, integration effort.
4. **Hybrid** — Use external bureau score as one feature, combine with proprietary scoring model.

**Integration point:** `CreditAssessment` entity linked to `LoanApplication`, displayed in admin review screen alongside applicant data.

### 4.2 AI Loan Recommendations

**Goal:** Suggest optimal loan products based on the borrower's financial profile.

**Logic (could start rule-based):**
```
IF income >= product.minIncome AND
   debt_to_income_ratio < 0.5 AND
   cibil_score >= product.minCibilScore
THEN eligible = true, probability = f(score, ratio, income_stability)
```

**Possible approaches:**
- **Phase 1 (rule-based):** Deterministic eligibility check + simple scoring formula
- **Phase 2 (ML):** Collaborative filtering or gradient-boosted model trained on application outcomes

### 4.3 AI Chatbot

**Goal:** Conversational assistant accessible from every page (floating widget) and as a full-page interface.

**Use cases:**
- FAQ (loan types, eligibility criteria, interest rates)
- Loan status check ("What's the status of my application?")
- Payment help ("When is my next EMI due?", "How do I set up auto-debit?")
- Financial tips ("How can I improve my credit score?")

**Requirements:**
- API key for OpenAI / Azure OpenAI / similar LLM provider
- Streaming responses for real-time UX

**Possible approaches:**
- **Semantic Kernel SDK** — .NET-native orchestration. Define "tools" that the LLM can invoke (e.g., `GetLoanStatus(applicationId)`, `GetNextEmi(loanId)`). The LLM decides when to call tools vs. answer directly.
- **Azure OpenAI Service** — GPT-4o with function calling. RAG (Retrieval-Augmented Generation) over FAQ documents for accurate answers.
- **Custom fine-tuned model** — If domain-specific accuracy is critical. Higher effort, better results.

**Architecture sketch:**
```
Blazor UI (chat component)
  → SignalR / REST → VelocityCredit.Api /ai/chat
    → Semantic Kernel orchestrator
      → LLM API (OpenAI / Azure OpenAI)
      → Tool: GetLoanStatus → MediatR → DB
      → Tool: GetPaymentHistory → MediatR → DB
      → Tool: SearchFAQ → vector search
```

### 4.4 AI Financial Insights

**Goal:** Proactive insights feed on the dashboard — spending pattern alerts, rate optimisation tips, EMI reminders.

**Example insights:**
- "Your spending increased 20% this month compared to your 3-month average"
- "You qualify for a lower interest rate based on your improved credit profile"
- "EMI of ₹8,885 due in 3 days — click to pay"
- "Your savings rate dropped to 12% — consider reducing discretionary spending"

**Possible approaches:**
- **Rule-based triggers** (start here) — threshold-based alerts on financial statement data
- **Anomaly detection** — ML.NET AnomalyDetection on monthly spending patterns
- **Trend analysis** — Python microservice (FastAPI) called via HTTP, or in-process .NET

---

## Phase 5: Admin Panel Enhancement 🟡 (Planned)

Building on the existing `VelocityCredit.AdminApi` to create a comprehensive back-office for loan officers.

### 5.1 Admin Dashboard

**Metrics:**
- Total users (registered, KYC verified)
- Applications pipeline (submitted → under review → approved/rejected)
- Active loans (count, total disbursed amount)
- EMI collection (this month: expected vs collected, overdue amount)
- Default rate (NPA %)
- Revenue (interest collected this month/quarter/year)

**Charts:**
- Application funnel (bar chart)
- Monthly disbursement volume (line chart)
- Portfolio quality breakdown (pie chart: Active/Overdue/NPA/Closed)
- Collection efficiency trend (line chart)

### 5.2 Loan Application Queue

**Features:**
- Filterable table: status, date range, amount range, risk score (🔮)
- Sort by: submission date, amount, risk level
- Quick actions: assign to reviewer, mark as priority
- Batch operations: bulk approve/reject (with confirmation)

### 5.3 Application Review Screen

**Layout:** Side-by-side panels:
- Left: Applicant information (profile, KYC docs, financial statement summary)
- Right: AI credit assessment (🔮 when available), risk factors, recommendation
- Bottom: Action bar — Approve (with conditions), Reject (with reason), Request More Info

### 5.4 Other Admin Screens

| Screen | Purpose |
|--------|---------|
| User Management | Search users, view KYC status, toggle account status |
| AI Model Dashboard 🔮 | Model accuracy metrics, retraining status, approval rate analysis |
| Razorpay Reconciliation | Match Razorpay payments to EMIs, flag mismatches, initiate refunds |
| Log Analyzer Admin | Aggregate financial insights, fraud detection flags, anomaly alerts |

### 5.5 Admin API Endpoints

```
GET   /api/v1/admin/dashboard/stats
GET   /api/v1/admin/dashboard/charts/{metric}
GET   /api/v1/admin/applications?status=&dateFrom=&dateTo=&minAmount=&maxAmount=
GET   /api/v1/admin/applications/{id}/full    (applicant + docs + assessment)
POST  /api/v1/admin/applications/{id}/approve  { conditions, notes }
POST  /api/v1/admin/applications/{id}/reject   { reason, notes }
POST  /api/v1/admin/applications/{id}/request-info { requiredDocuments, message }
GET   /api/v1/admin/users?search=&kycStatus=
PUT   /api/v1/admin/users/{id}/status          { isActive }
GET   /api/v1/admin/payments/reconciliation
POST  /api/v1/admin/payments/{id}/refund
GET   /api/v1/admin/analytics/aggregate
```

---

## Phase 6: Profile & Settings 🟢 (Planned)

### 6.1 User Profile

- Avatar upload (stored in Azure Blob / local FS)
- Editable personal fields (name, phone, address)
- KYC status badge with progress indicator
- Linked bank accounts list
- Credit score display (🔮 when available)

### 6.2 Security Settings

- Change password (old + new + confirm)
- Two-Factor Authentication (TOTP via authenticator app)
- Active sessions list with "Revoke" per session
- Login history (IP, device, timestamp)

### 6.3 Notification Preferences

Toggle matrix:

| Event | Email | SMS | Push |
|-------|-------|-----|------|
| EMI Due Reminder | ☑ | ☑ | ☑ |
| Payment Confirmation | ☑ | ☐ | ☑ |
| Loan Status Change | ☑ | ☑ | ☑ |
| AI Insights 🔮 | ☑ | ☐ | ☑ |
| Security Alerts | ☑ | ☑ | ☑ |

### 6.4 Document Vault

- Categorised grid: ID Proofs, Financial Docs, Loan Agreements
- Preview (image/PDF), download, re-upload, expiry alerts
- Documents shared across applications automatically

---

## Complete Screen Map (48 screens)

| # | Module | Screen | Route | Status |
|---|--------|--------|-------|--------|
| 1 | Auth | Login | `/login` | ✅ Exists |
| 2 | Auth | Register | `/register` | ✅ Exists |
| 3 | Auth | Forgot Password | `/forgot-password` | 📋 Planned |
| 4 | Auth | Reset Password | `/reset-password/{token}` | 📋 Planned |
| 5 | Auth | Email Verification | `/verify-email/{token}` | 📋 Planned |
| 6 | Auth | KYC Onboarding | `/onboarding/kyc` | 📋 Planned |
| 7 | Dashboard | Dashboard Home | `/dashboard` | 📋 Planned |
| 8 | Dashboard | Notifications | `/notifications` | 📋 Planned |
| 9 | Loans | Loan Products | `/loans` | 📋 Planned |
| 10 | Loans | Loan Calculator | `/loans/calculator` | 📋 Planned |
| 11 | Loans | Apply — Personal Info | `/loans/apply/personal-info` | 📋 Planned |
| 12 | Loans | Apply — Financial Info | `/loans/apply/financial-info` | 📋 Planned |
| 13 | Loans | Apply — Documents | `/loans/apply/documents` | 📋 Planned |
| 14 | Loans | Apply — Review | `/loans/apply/review` | 📋 Planned |
| 15 | Loans | Apply — Success | `/loans/apply/success` | 📋 Planned |
| 16 | Loan Mgmt | My Loans | `/my-loans` | 📋 Planned |
| 17 | Loan Mgmt | Loan Detail | `/my-loans/{loanId}` | 📋 Planned |
| 18 | Loan Mgmt | Repayment Schedule | `/my-loans/{loanId}/schedule` | 📋 Planned |
| 19 | Loan Mgmt | Loan Tracker | `/my-loans/{loanId}/track` | 📋 Planned |
| 20 | Payments | Pay EMI | `/payments/pay-emi/{loanId}` | 📋 Planned |
| 21 | Payments | Payment Methods | `/payments/methods` | 📋 Planned |
| 22 | Payments | Payment History | `/payments/history` | 📋 Planned |
| 23 | Payments | Payment Success | `/payments/success` | 📋 Planned |
| 24 | Payments | Payment Failed | `/payments/failed` | 📋 Planned |
| 25 | Payments | Auto-Debit Setup | `/payments/auto-debit` | 📋 Planned |
| 26 | Payments | Disbursement Status | `/payments/disbursement/{loanId}` | 📋 Planned |
| 27 | Analytics | Upload Transaction Log | `/analytics/upload` | 📋 Planned |
| 28 | Analytics | Transaction Viewer | `/analytics/transactions` | 📋 Planned |
| 29 | Analytics | Smart Statement | `/analytics/statement` | 📋 Planned |
| 30 | Analytics | Income Analysis | `/analytics/income` | 📋 Planned |
| 31 | Analytics | Expense Analysis | `/analytics/expenses` | 📋 Planned |
| 32 | Analytics | Savings Analysis | `/analytics/savings` | 📋 Planned |
| 33 | AI 🔮 | Credit Assessment | `/ai/credit-score` | 🔮 Future |
| 34 | AI 🔮 | Loan Recommendations | `/ai/recommendations` | 🔮 Future |
| 35 | AI 🔮 | Chatbot Widget | *(floating)* | 🔮 Future |
| 36 | AI 🔮 | Chatbot Full Page | `/ai/chat` | 🔮 Future |
| 37 | AI 🔮 | Financial Insights | `/ai/insights` | 🔮 Future |
| 38 | Profile | User Profile | `/profile` | 📋 Planned |
| 39 | Profile | Security Settings | `/settings/security` | 📋 Planned |
| 40 | Profile | Notification Prefs | `/settings/notifications` | 📋 Planned |
| 41 | Profile | Document Vault | `/profile/documents` | 📋 Planned |
| 42 | Admin | Admin Dashboard | `/admin` | 📋 Planned |
| 43 | Admin | Applications Queue | `/admin/applications` | 📋 Planned |
| 44 | Admin | Application Review | `/admin/applications/{id}` | 📋 Planned |
| 45 | Admin | User Management | `/admin/users` | 📋 Planned |
| 46 | Admin | AI Model Dashboard | `/admin/ai-dashboard` | 🔮 Future |
| 47 | Admin | Razorpay Reconciliation | `/admin/payments` | 📋 Planned |
| 48 | Admin | Log Analyzer Admin | `/admin/log-analysis` | 📋 Planned |

---

## Tech Stack Additions

| Component | Technology | License | Status |
|-----------|-----------|---------|--------|
| Payments | Razorpay .NET SDK | MIT | 📋 Planned |
| AI / ML | ML.NET / Azure AI | MIT / Commercial | 🔮 Future |
| Chatbot | OpenAI API / Semantic Kernel | MIT / Usage-based | 🔮 Future |
| CSV Parsing | CsvHelper | Apache 2.0 | 📋 Planned |
| XLS Parsing | EPPlus (or ClosedXML) | Polyform NC (or MIT) | 📋 Planned |
| PDF Parsing | PdfPig | Apache 2.0 | 📋 Planned |
| Charts | MudBlazor Charts | MIT | 📋 Planned |
| File Storage | Azure Blob Storage / Local FS | — | 📋 Planned |
| Notifications | SendGrid (email) / Twilio (SMS) | Usage-based | 📋 Planned |

---

## Delivery Timeline (Estimated)

| Phase | Scope | Estimated Effort | Priority |
|-------|-------|-----------------|----------|
| Phase 1 | Foundation | ✅ Complete | — |
| Phase 2 | Core Lending (21 screens, domain model, API) | 6–8 weeks | 🔴 Critical |
| Phase 3 | Payments + Log Analyzer (13 screens) | 4–6 weeks | 🔴 Critical |
| Phase 4 | AI Features (5 screens) | 4–6 weeks (depends on approach) | 🟡 High |
| Phase 5 | Admin Enhancement (7 screens) | 3–4 weeks | 🟡 High |
| Phase 6 | Profile & Settings (4 screens) | 2–3 weeks | 🟢 Medium |

> Estimates assume a single developer. Phases 2 and 3 can partially overlap (e.g., Razorpay SDK integration can start while loan application UI is being built).

---

## Risk Register

| Risk | Impact | Mitigation |
|------|--------|-----------|
| Razorpay API changes | Payment flow breaks | Pin SDK version, monitor changelog, integration tests |
| EPPlus licensing for commercial use | Legal risk | Evaluate ClosedXML (MIT) as alternative, or purchase license |
| AI model accuracy (credit scoring) | Bad loan decisions | Start rule-based, A/B test with ML model, keep human review |
| OpenAI API cost | Budget overrun for chatbot | Implement response caching, rate limiting, consider smaller models |
| Bank statement format variations | Parser failures | Build format-agnostic parser, add format detection, user feedback loop |
| Concurrent EMI payments | Double-payment risk | Idempotency keys on Razorpay orders, database-level uniqueness constraint |

---

## Related Documentation

- [System Architecture Overview](SYSTEM_ARCHITECTURE_OVERVIEW.md) — Module architecture and data flows
- [Frontend Screens Map](FRONTEND_SCREENS_MAP.md) — Full UX breakdown for all 48 screens
- [Architecture Guide](ARCHITECTURE.md) — Clean Architecture foundation patterns
- [Development Guide](DEVELOPMENT_GUIDE.md) — How to add new entities and CQRS handlers
- [Database Guide](DATABASE_GUIDE.md) — Migrations, seeding, concurrency control

---

**Last Updated**: 2026-04-12  
**Maintained by**: Velocity Credit Development Team
