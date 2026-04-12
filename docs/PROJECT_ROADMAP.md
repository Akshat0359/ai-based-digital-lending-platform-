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

### 2.1a Domain Rules & Business Logic

#### Loan/Application Status State Machine

```
                        ┌──────────────────────────────────────────────────┐
                        │             APPLICATION LIFECYCLE                 │
                        └──────────────────────────────────────────────────┘

   Draft ──→ Submitted ──→ UnderReview ──→ Approved ──→ Disbursed ──→ Active ──→ Closed
                                    │                │                       │
                                    └──→ Rejected    └──→ Cancelled          ├──→ DefaultedNPA
                                                                             └──→ WrittenOff

   Rules:
   • Draft      → Submitted    : All required fields filled, documents uploaded
   • Submitted  → UnderReview  : Admin picks up the application for review
   • UnderReview→ Approved     : Admin approves; triggers Loan creation + EMI generation
   • UnderReview→ Rejected     : Admin rejects; rejection reason stored
   • Approved   → Disbursed    : Razorpay Routes transfer initiated
   • Disbursed  → Active       : Funds confirmed received by borrower
   • Approved   → Cancelled    : Borrower withdraws before disbursement
   • Active     → Closed       : All EMIs paid (FullPayment or Foreclosure)
   • Active     → DefaultedNPA : 90+ days past due, NPA classification
   • DefaultedNPA → WrittenOff : Legal process exhausted, write-off approved
```

#### EMI Calculation Formula (Reducing Balance Method)

```
           P × r × (1 + r)^n
  EMI =  ─────────────────────
              (1 + r)^n - 1

  where:
    P = Principal amount (loan disbursed amount)
    r = Monthly interest rate = Annual rate / 12 / 100
    n = Tenure in months

  Example: ₹1,00,000 at 12% p.a. for 12 months
    r = 12 / 12 / 100 = 0.01
    EMI = 100000 × 0.01 × (1.01)^12 / ((1.01)^12 - 1)
        = 100000 × 0.01 × 1.126825 / 0.126825
        = ₹8,884.88 per month

  Total Interest = (EMI × n) - P = (8884.88 × 12) - 100000 = ₹6,618.56
```

The planned `CalculateEmiQuery` handler will implement this formula in `VelocityCredit.Application`.
EMI schedule generation (planned in `DisburseLoanCommandHandler`) will use the same formula to produce each `EMI` entity, computing `PrincipalComponent`, `InterestComponent`, and `RemainingBalance` per installment.

#### Late Fee Calculation

```
  LateFee = OutstandingEmiAmount × DailyPenaltyRate × OverdueDays

  where:
    DailyPenaltyRate = AnnualPenaltyRate / 365
    OverdueDays      = Current date − EMI due date (only if status = Overdue)

  Example: ₹8,885 EMI, 2% p.a. penalty, 10 days overdue
    DailyPenaltyRate = 0.02 / 365 = 0.00005479
    LateFee          = 8885 × 0.00005479 × 10 = ₹4.87

  Planned implementation: late fees will be calculated in the
  RecordEmiPaymentCommand and ForeCloseLoanCommand handlers once
  those are introduced. They will appear as a line item on the
  payment receipt and be tracked in the EMI.LateFee column.
```

### 2.1b Concurrency & Data Integrity

| Concern | Mechanism | Where Applied |
|---------|-----------|--------------|
| **Optimistic Concurrency** | SQL Server `rowversion` column (`RowVersion byte[]`) on every entity | `BaseEntity` → all lending entities will inherit it; EF throws `DbUpdateConcurrencyException` on stale updates, mapped to HTTP 409 in middleware |
| **Idempotency Keys** | `RazorpayPaymentId` unique constraint on `Payment` table; `receipt` field (order-id) on Razorpay orders | Planned for repayment entities; prevents double-payment from UI retries or webhook retries |
| **EMI Uniqueness** | Composite unique index on `EMI(LoanId, InstallmentNumber)` | Planned for EMI schedule persistence; prevents duplicate EMI rows from concurrent disbursement calls |
| **Transactional Command Handling** | DB transactions around state-mutating commands | Currently handled per-operation; a dedicated MediatR `TransactionBehavior` is planned for multi-step commands like `DisburseLoanCommand` |
| **Soft Delete** | `IsDeleted` flag + EF global query filter | Implemented in `ApplicationDbContext.SaveChangesAsync()`; deleted records preserved for audit |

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
- `ValidationBehavior` — FluentValidation on all commands ✅ (active)
- `PerformanceBehavior` — execution-time monitoring for requests ✅ (active)
- `TransactionBehavior` — wrap multi-step commands in DB transactions 📋 (planned for Phase 2)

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

### 3.1a Payment Orchestration Pipeline

Inspired by the payment orchestration analysis of the [RahulAutade2288/real-time-payment-architecture-orchestration](https://github.com/RahulAutade2288/real-time-payment-architecture-orchestration) reference repo (see [Reference Analysis](#payment-orchestration-patterns--reference-analysis) at the end of this document), the following step-based pipeline describes how a payment flows through Velocity Credit:

```
Receive Payment Request (API: POST /payments/create-order)
  │
  ├─→ Step 1: Validate
  │     • Verify loan is Active, EMI is Due/Overdue
  │     • Confirm amount matches EMI TotalAmount + LateFee
  │     • Check Razorpay PaymentId not already recorded (idempotency)
  │
  ├─→ Step 2: Create Razorpay Order (via IRazorpayService)
  │     • Generate order_id with receipt = "vc-emi-{loanId}-{emiId}"
  │     • Store order_id + amount in pending PaymentAttempt record
  │
  ├─→ Step 3: Await User Checkout (Client-side)
  │     • Blazor UI displays Razorpay Checkout JS popup
  │     • User selects payment method (card/UPI/netbanking)
  │     • Razorpay returns razorpay_payment_id + signature
  │
  ├─→ Step 4: Receive Webhook (POST /payments/webhook)
  │     • Razorpay sends payment.captured event
  │     • Validate HMAC-SHA256 signature with WebhookSecret
  │     • Deduplicate: skip if RazorpayPaymentId already exists in DB
  │
  ├─→ Step 5: Enrich
  │     • Correlate RazorpayPaymentId to EMI via receipt field
  │     • Add metadata: gateway, method, bank, payment timestamp
  │
  ├─→ Step 6: Post to Ledger
  │     • Update EMI.Status = Paid, EMI.PaidAt = now, EMI.PaidAmount
  │     • Update Loan.RemainingPrincipal (recalculate after payment)
  │     • If all EMIs paid → update Loan.Status = Closed
  │
  ├─→ Step 7: Notify
  │     • Send payment confirmation email (SendGrid)
  │     • Send in-app notification
  │
  └─→ Step 8: Complete
        • Write audit log entry with CorrelationId, all step timestamps
        • Return 200 OK to webhook caller
```

### 3.1b PaymentOrchestrationContext

A lightweight C# value object (in `VelocityCredit.Domain.Payments`) that tracks the full payment lifecycle. Adapted from the Java `PaymentOrchestrationContext` in the reference repo but idiomatic for .NET:

```csharp
namespace VelocityCredit.Domain.Payments;

/// <summary>
/// Tracks correlation, current step, and audit trail for a payment flow.
/// Passed through the RecordEmiPaymentCommandHandler pipeline.
/// </summary>
public sealed record PaymentOrchestrationContext
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();
    public string CurrentStep { get; private set; } = "Initialised";
    public Dictionary<string, object> Attributes { get; } = new();
    public List<AuditEntry> AuditTrail { get; } = new();

    public void AdvanceTo(string step)
    {
        CurrentStep = step;
        AuditTrail.Add(new AuditEntry(step, DateTimeOffset.UtcNow));
    }

    public void SetAttribute(string key, object value)
        => Attributes[key] = value;

    public T? GetAttribute<T>(string key)
        => Attributes.TryGetValue(key, out var val) && val is T typedValue ? typedValue : default;
}

public record AuditEntry(string Step, DateTimeOffset Timestamp);
```

In the planned implementation, a `RecordEmiPaymentCommandHandler` would create a `PaymentOrchestrationContext` at the start and call `AdvanceTo(step)` as it progresses through the pipeline. The completed audit trail would be serialised to JSON and stored in a `Payment.OrchestrationAudit` column for compliance and debugging once that entity and column exist.

### 3.1c Compensation & Rollback Strategy

When a step fails mid-payment, the following compensation actions apply:

| Failure Point | System State | Compensation Action |
|---|---|---|
| Razorpay order creation fails | No order in Razorpay, no DB record | Return error to user — no cleanup needed; user retries |
| Checkout abandoned by user | Razorpay order exists, no payment | Razorpay order expires after 15 min automatically |
| Webhook signature invalid | DB unchanged | Log security alert, reject request with 400 |
| Webhook received but EMI update fails | Razorpay shows "captured", DB shows EMI still Due | Webhook retried by Razorpay (up to 5 times); admin alert raised; Payment record in "Processing" state pending retry |
| EMI marked Paid but notification fails | EMI correctly updated, user not notified | Non-critical: log error, retry async via background job |
| Disbursement transfer fails (Razorpay Routes) | Loan Approved, no money moved | Mark Loan.Status = PendingDisbursement; admin manually retriggers |
| Loan closure (Foreclosure) fails mid-update | Partial state possible | Wrapped in a DB transaction (via planned `TransactionBehavior`) — full rollback on exception |

> **Implementation note:** Compensation logic lives in `VelocityCredit.Application.Payments` as an `ICompensationHandler` interface, with a concrete `RazorpayCompensationHandler` implementation registered via DI.

### 3.1d Why MediatR IS Our Orchestration

> 💡 **Key Insight from Reference Analysis**

The reference repo's `PaymentOrchestrator.orchestrateSimple()` runs a sequential list of steps inside a single method. Our **MediatR pipeline behaviours** implement the exact same pattern — but in a more testable, extensible, .NET-native way:

```
Reference Repo (Java):                  Velocity Credit (.NET):
──────────────────────────────          ────────────────────────────────────────────────
PaymentOrchestrator                     MediatR Pipeline (current + planned)
  .orchestrateSimple()                    → ValidationBehavior      ✅ (active)
     → validate()                              (FluentValidation: amount, loan status)
     → enrich()                          → PerformanceBehavior      ✅ (active)
     → transform()                             (execution-time monitoring)
     → fraudCheck()                      → TransactionBehavior      📋 (planned)
     → route()                                 (DB transaction wraps entire handler)
     → postToLedger()                    → RecordEmiPaymentCommandHandler 📋 (planned)
     → notify()                                (validate → create order → enrich →
     → complete()                               post to ledger → notify → complete)
```

**Advantages of our approach:**
- Each behaviour is independently unit-testable without touching the handler
- New cross-cutting concerns (e.g., rate limiting, idempotency checking) added as new behaviours without modifying existing code
- MediatR handles the pipeline wiring via DI — no manual orchestrator class needed
- `IRequest`/`IRequestHandler` contracts enforce strong typing

The reference repo's `SagaCoordinator`, `CompensationHandler`, `WorkflowDefinition`, and `WorkflowRegistry` classes are all **stubs** (identical `Map<String, Object>` metadata bags with no implementation). The planned `TransactionBehavior` will provide actual saga-like atomicity, and the planned `ICompensationHandler` will provide actual rollback logic.

### 3.1e Idempotency

Preventing double payments is critical. Three layers of protection:

| Layer | Mechanism | Where |
|-------|-----------|-------|
| **Razorpay `receipt` field** | Set to `"vc-emi-{loanId}-{installmentNumber}"` when creating order; Razorpay rejects duplicate receipts | `IRazorpayService.CreateOrderAsync()` |
| **DB unique constraint** | `UNIQUE INDEX IX_Payment_RazorpayPaymentId` on `Payment.RazorpayPaymentId` | EF migration |
| **Webhook deduplication** | Before processing webhook, check if `RazorpayPaymentId` already exists in Payment table; if yes, return 200 immediately | `RazorpayWebhookHandler` |

The combination ensures that even if Razorpay retries a webhook 5 times, only one EMI payment record is ever created.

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

### 3.2a Parser Strategy Pattern

The file parsers follow the **Strategy Pattern**, making it easy to add new formats:

```csharp
namespace VelocityCredit.Application.Analytics;

/// <summary>
/// Strategy interface for parsing bank statements into normalised transactions.
/// Implementations registered in DI by file type.
/// </summary>
public interface ITransactionParser
{
    bool CanParse(string contentType, string fileExtension);
    Task<IReadOnlyList<RawTransactionRow>> ParseAsync(Stream fileStream, CancellationToken ct);
}

// Implementations:
public class CsvTransactionParser : ITransactionParser
{
    // Uses CsvHelper with dynamic column mapping (header detection)
    // Handles: HDFC, SBI, ICICI, Axis CSV export formats
}

public class ExcelTransactionParser : ITransactionParser
{
    // Uses EPPlus (or ClosedXML) to read .xls / .xlsx
    // Detects header row, maps Date/Description/Debit/Credit columns
}

public class PdfTransactionParser : ITransactionParser
{
    // Uses PdfPig to extract text, then regex-based table detection
    // Handles: e-statement PDFs from major Indian banks
}
```

**Resolution (in `TransactionParserResolver`):**
```csharp
public ITransactionParser Resolve(string contentType, string extension)
    => _parsers.FirstOrDefault(p => p.CanParse(contentType, extension))
       ?? throw new UnsupportedFileFormatException(extension);
```

Adding a new bank format or file type requires only a new `ITransactionParser` implementation — no changes to existing parsers or the pipeline.

### 3.2b Transaction Categorisation Rules Engine

Transactions are categorised by a rules engine that evaluates description keywords in priority order:

```csharp
public sealed class TransactionCategorizationEngine
{
    private static readonly IReadOnlyList<CategoryRule> Rules = new[]
    {
        // Priority rules (checked first):
        new CategoryRule("Salary Income",  new[] { "salary", "payroll", "ctc", "stipend" },    CategoryType.Income),
        new CategoryRule("Freelance",      new[] { "freelance", "consulting", "invoice" },      CategoryType.Income),
        new CategoryRule("EMI / Loan",     new[] { "emi", "loan repay", "instalment" },        CategoryType.Expense),
        new CategoryRule("Rent",           new[] { "rent", "housing", "pg", "hostel" },        CategoryType.Expense),
        new CategoryRule("Groceries",      new[] { "swiggy", "zomato", "bigbasket", "blinkit","grocer" }, CategoryType.Expense),
        new CategoryRule("Utilities",      new[] { "electricity", "water", "broadband", "gas" }, CategoryType.Expense),
        new CategoryRule("Insurance",      new[] { "insurance", "lic", "premium" },            CategoryType.Expense),
        new CategoryRule("Fuel",           new[] { "petrol", "diesel", "fuel", "bp", "hpcl" },CategoryType.Expense),
        new CategoryRule("ATM / Cash",     new[] { "atm", "cash withdrawal" },                 CategoryType.Expense),
        new CategoryRule("Transfer",       new[] { "neft", "imps", "rtgs", "upi", "transfer" },CategoryType.Transfer),
        // Fallback:
        new CategoryRule("Other",          Array.Empty<string>(),                              CategoryType.Other),
    };

    public string Categorise(string description)
    {
        var lower = description.ToLowerInvariant();
        return Rules.First(r => r.Matches(lower)).Name;
    }
}
```

**Extensibility:** New rules are added to the `Rules` list. The engine is registered as a singleton and is fully unit-testable with keyword-accuracy assertions.

**Future enhancement:** Replace keyword matching with a trained text classification model (ML.NET `TextClassification`) once sufficient labelled data is available from user feedback.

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

### 4.1a Credit Scoring Pipeline

```
┌──────────────────────┐    ┌──────────────────────┐
│  Financial Statement  │    │   Borrower Profile    │
│  (Log Analyzer output)│    │   (Income, KYC, CIBIL)│
└──────────┬───────────┘    └──────────┬────────────┘
           │                           │
           └─────────┬─────────────────┘
                     ▼
           ┌──────────────────────────────┐
           │     Feature Extraction        │
           │  • Debt-to-Income Ratio       │
           │  • Income Stability Score     │
           │  • Savings Rate               │
           │  • Expense Consistency        │
           │  • EMI Obligations (existing) │
           │  • CIBIL Score (if available) │
           └──────────┬───────────────────┘
                      ▼
           ┌──────────────────────────────┐
           │     Model Inference           │
           │  (ML.NET / Azure AI / API)    │
           └──────────┬───────────────────┘
                      ▼
           ┌──────────────────────────────┐
           │     CreditAssessment Entity   │
           │  • VelocityScore (0–1000)     │
           │  • RiskLevel (Low/Med/High)   │
           │  • RiskFactors (list)         │
           │  • Suggestions (list)         │
           │  • ApprovalProbability (%)    │
           └──────────────────────────────┘
```

### 4.1b Model Selection Decision Matrix

| Dimension | **ML.NET (in-process)** | **Azure Machine Learning** | **External Bureau API** |
|-----------|------------------------|---------------------------|------------------------|
| **Cost** | Free (open-source) | Azure compute + storage cost | Per-query fee (₹5–₹50) |
| **Accuracy** | Depends on training data quality | High (AutoML, feature engineering) | Industry-standard (CIBIL) |
| **Latency** | Very low (< 10ms, in-process) | 50–200ms (REST call) | 500ms–2s (network) |
| **Maintenance** | Model retraining required | Managed service handles scaling | None (vendor managed) |
| **Offline Capability** | ✅ Yes | ❌ No | ❌ No |
| **Training Data Required** | ✅ Yes (historical loans) | ✅ Yes | ❌ No |
| **GDPR / Data Privacy** | ✅ Data stays in your infra | ⚠️ Data sent to Azure | ⚠️ Data sent to bureau |
| **Recommended Phase** | Phase 4 (once data available) | Phase 4b (scale-up) | Phase 4a (MVP, immediate) |

**Recommended approach:** Start with External Bureau API (CIBIL via CRIF/Experian) for immediate credit scores, combine with a simple rule-based in-house scoring for income/expense signals. Migrate to ML.NET model once sufficient historical loan outcome data exists.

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

**Concrete Semantic Kernel + MediatR integration pattern:**

```csharp
// In VelocityCredit.Application.AI:
public class LoanStatusTool
{
    private readonly IMediator _mediator;

    [KernelFunction("get_loan_status")]
    [Description("Get the current status and next EMI details for the user's loan")]
    public async Task<string> GetLoanStatusAsync(
        [Description("The loan ID")] string loanId,
        KernelArguments args)
    {
        var query = new GetLoanByIdQuery(Guid.Parse(loanId));
        var result = await _mediator.Send(query);
        return result.IsSuccess
            ? $"Loan {loanId}: Status={result.Value.Status}, NextEmi={result.Value.NextEmiDueDate:d}, Amount=₹{result.Value.NextEmiAmount}"
            : "Loan not found or access denied.";
    }
}

// Registration:
builder.Services.AddKernel()
    .AddOpenAIChatCompletion("gpt-4o", builder.Configuration["OpenAI:ApiKey"])
    .AddFromType<LoanStatusTool>();
```

This pattern means **each chatbot tool is a thin adapter** over an existing MediatR query — no business logic is duplicated. The chatbot reuses the same authorisation and data access as the REST API.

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

### 5.4a Reconciliation Algorithm

The reconciliation screen matches Razorpay settlement payouts to EMI payment records:

```
1. Fetch Razorpay Settlement Report (CSV export or Settlements API)
   → Each row: settlement_id, payment_id, amount, fees, settled_at

2. For each Razorpay payment_id in settlement:
   a. Look up Payment record by RazorpayPaymentId
   b. If found → mark Payment.ReconciliationStatus = Matched
      If NOT found → flag as Unmatched (possible ghost payment)

3. For each Payment record with Status = Paid in date range:
   a. Check if RazorpayPaymentId appears in settlement report
   b. If NOT present → flag as Missing (payment in DB but not in settlement)

4. Generate reconciliation summary:
   ├── Matched:   N payments, ₹X total
   ├── Unmatched: N payments (in Razorpay, not in DB) → alert admin
   └── Missing:   N payments (in DB, not in settlement) → investigate

5. Admin actions:
   ├── "Mark as Manually Verified" → sets ReconciliationStatus = ManuallyVerified
   ├── "Initiate Refund" → calls IRazorpayService.CreateRefundAsync()
   └── "Export Report" → downloads CSV for finance team
```

**Query to detect mismatches:** `GetReconciliationReportQuery` in `VelocityCredit.Application.Admin` — runs daily via a scheduled background job (or on-demand from admin UI).

### 5.4b Admin Audit Trail Requirements

All admin actions must be logged to an immutable audit trail:

| Action | Fields Logged |
|--------|--------------|
| Application Approve/Reject | AdminUserId, ApplicationId, Decision, Reason, Timestamp |
| Loan Disburse | AdminUserId, LoanId, Amount, RazorpayRouteTransferId, Timestamp |
| User Account Disable | AdminUserId, TargetUserId, Reason, Timestamp |
| Refund Initiated | AdminUserId, PaymentId, RefundAmount, Reason, Timestamp |
| Reconciliation Override | AdminUserId, PaymentId, OldStatus, NewStatus, Notes, Timestamp |

Implementation: `AdminAuditLog` entity in `VelocityCredit.Domain`, written by `AdminAuditBehaviour` (MediatR pipeline behaviour registered only for admin commands). Stored in append-only fashion — no updates, no soft-deletes on audit records.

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

#### 6.2a 2FA Implementation Detail (TOTP)

```
Enrolment flow:
  1. User clicks "Enable 2FA" in Security Settings
  2. Server generates a random 20-byte TOTP secret (Base32 encoded)
  3. Server returns:
     - QR code image (otpauth:// URI encoded as PNG via QRCoder library)
     - Manual entry code (Base32 secret for fallback)
  4. User scans QR with Google Authenticator / Authy / MS Authenticator
  5. User enters 6-digit TOTP to confirm setup
  6. Server verifies token using OTP.NET library (30-second window ± 1 step)
  7. On success: encrypt + store TotpSecret in User record; IsTotp2faEnabled = true
  8. Display 10 single-use backup codes (store hashed)

Login flow (when 2FA enabled):
  1. Standard email/password login succeeds → return partial JWT (2FA pending claim)
  2. Frontend redirects to /login/verify-2fa
  3. User enters 6-digit TOTP
  4. Server validates TOTP → return full JWT with standard claims
  5. Replay prevention: track last-used TOTP counter

Libraries:
  • OTP.NET (NuGet) — TOTP generation and verification, RFC 6238 compliant
  • QRCoder (NuGet) — QR code image generation for otpauth:// URI
```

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

#### 6.4a Document Vault Security

| Concern | Implementation |
|---------|---------------|
| **Access control** | Signed URLs with expiry (15 min for preview, 5 min for download). Generated by `IDocumentStorageService.GetSignedUrlAsync()`. Direct blob URL never exposed to client. |
| **Content-type validation** | Server-side MIME type sniffing (reads file header bytes, not just extension). Allowed types: `image/jpeg`, `image/png`, `application/pdf`. Rejected files return 415 Unsupported Media Type. |
| **File size limit** | Hard limit of 5 MB per file enforced at API level before streaming to storage. |
| **Virus scanning** | Integration with Azure Defender for Storage (blob scan on upload trigger) or ClamAV sidecar in Docker. File remains in quarantine status until scan completes. |
| **Encryption at rest** | Azure Blob Storage with Microsoft-managed keys (SSE). Upgrade to Customer-Managed Keys (CMK) for compliance requirements. |
| **Audit trail** | Every download and preview logged to `DocumentAccessLog` with UserId, DocumentId, Action (Preview/Download), IP, Timestamp. |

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
| Webhook delivery failure (Razorpay retry) | EMI not marked paid | Idempotent webhook handler + Razorpay retry up to 5 times; admin alert if all retries fail |
| Mid-payment DB failure (captured but not recorded) | Payment lost in limbo | `PaymentOrchestrationContext` audit trail; reconciliation job detects within 24h; compensation via `ICompensationHandler` |
| TOTP secret storage breach | Account takeover risk | Encrypt TOTP secrets in DB using data protection API (`IDataProtector`), never log raw secrets |
| Document virus in vault | Malicious file upload | Quarantine-first upload flow; scan before making file accessible |
| NPA rate exceeds projections | Portfolio impairment | Early warning system (30/60/90 DPD buckets), proactive customer outreach, write-off provisioning |

---

## Non-Functional Requirements

### Performance Targets

| Operation | Target | Measurement Point |
|-----------|--------|-------------------|
| Read API responses (GET) | < 200ms (p95) | API gateway |
| Write API responses (POST/PUT) | < 500ms (p95) | API gateway |
| Razorpay webhook processing | < 5 seconds end-to-end | Webhook receipt to EMI updated |
| Log Analyzer file parse (CSV, ≤ 1000 rows) | < 3 seconds | Upload endpoint |
| AI credit score generation | < 10 seconds | Credit assessment request |
| Blazor page initial load | < 2 seconds | First Contentful Paint |

### Availability

| Target | Notes |
|--------|-------|
| **99.9% uptime** | ≈ 8.7 hours downtime/year |
| Planned maintenance window | Sundays 02:00–04:00 IST |
| RTO (Recovery Time Objective) | < 1 hour |
| RPO (Recovery Point Objective) | < 15 minutes (SQL Server backups every 15 min) |

### Scalability

- **.NET Aspire** enables horizontal scaling: each service (Api, AdminApi, Web) scales independently
- **Stateless API design** — JWT auth, no server-side session state, enables scale-out without sticky sessions
- **Database**: SQL Server elastic pools for dev/staging; Azure SQL Hyperscale for production scale
- **Background jobs**: Hangfire or .NET Aspire job orchestration for scheduled tasks (reconciliation, EMI reminders, AI scoring batch)

---

## Payment Orchestration Patterns — Reference Analysis

This section documents our analysis of the [RahulAutade2288/real-time-payment-architecture-orchestration](https://github.com/RahulAutade2288/real-time-payment-architecture-orchestration) Java reference repo and what we adopted, already had, or chose not to include.

### What We Adopted (Concepts)

| Reference Repo Concept | Adopted As | Location in Velocity Credit |
|------------------------|------------|----------------------------|
| `PaymentOrchestrationContext.java` — mutable state bag with audit trail | `PaymentOrchestrationContext` C# record | `VelocityCredit.Domain.Payments` (Phase 3) |
| `CompensationHandler.java` — rollback concept | `ICompensationHandler` interface + `RazorpayCompensationHandler` | `VelocityCredit.Application.Payments` (Phase 3) |
| `OrchestrationStep.java` — step enum for real-time visibility | `PaymentStep` enum + `AuditEntry` list in context | `VelocityCredit.Domain.Payments` (Phase 3) |

### What We Already Had (No Action Needed)

| Reference Repo Concept | Our Existing Coverage | Status |
|------------------------|----------------------|--------|
| **Sequential orchestration pipeline** | MediatR pipeline behaviours (`ValidationBehaviour` → `LoggingBehaviour` → `TransactionBehaviour` → Handler) | ✅ Built |
| **Validation** | FluentValidation in `ValidationBehaviour` | ✅ Built |
| **Retry policy** | Polly resilience via `.NET Aspire ServiceDefaults` | ✅ Built |
| **Observability (correlation IDs, traces)** | OpenTelemetry via Aspire (traces, metrics, logs) | ✅ Built |
| **Repository pattern** | `IRepository<T>` with EF Core implementation | ✅ Built |
| **Result pattern** | `Result<T>` across all handlers | ✅ Built |
| **Audit tracking** | EF Core interceptors (`CreatedBy`, `ModifiedAt`, etc.) | ✅ Built |

### What Didn't Apply

| Reference Repo Aspect | Reason Not Applicable |
|-----------------------|----------------------|
| Java / Spring source code | Language mismatch (C# / .NET 10) — no code portability |
| Swing desktop UI | Velocity Credit is a Blazor WebAssembly web application |
| JDBC direct database access (`Conn.java`) | We use EF Core with repository pattern + Testcontainers |
| ATM operations (deposit, withdraw, fast cash) | Velocity Credit is a lending platform, not an ATM simulator |
| ISO 20022 message formats (pacs.008, pain.001) | Not required for Razorpay integration; relevant only for NPCI/bank direct integration (deferred) |
| `SagaCoordinator`, `WorkflowRegistry`, `AsyncTaskExecutor` | All are empty stubs in the reference repo — no actual implementation to adopt |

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
