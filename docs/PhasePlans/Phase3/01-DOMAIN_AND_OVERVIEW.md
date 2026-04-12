# Phase 3: Payments & Financial Analysis — Detailed Implementation Guide

> **Purpose:** This document expands Phase 3 of the PROJECT_ROADMAP into an exhaustive, implementation-ready specification. It covers every new domain entity, business rule, API contract, UI screen, database design, test strategy, and edge case — providing enough detail for a developer to implement the entire Payments & Financial Analysis module without ambiguity.
>
> **Audience:** Developers, architects, and code reviewers working on Velocity Credit.
>
> **Prerequisite:** Phase 2 (Core Lending System) must be complete. This document assumes the domain entities (`Loan`, `Emi`, `Borrower`, `LoanApplication`, `Document`), CQRS patterns, and infrastructure from Phase 2 are in place.

---

## Document Index

| # | File | Contents |
|---|------|----------|
| 1 | **01-DOMAIN_AND_OVERVIEW.md** (this file) | Executive Summary, Domain Entities, Enums, Value Objects, Domain Rules & Business Logic |
| 2 | [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) | CQRS Handlers, Validators, Pipeline Behaviours, Repositories, EF Core, Razorpay Service, Parsers, Notifications, Background Jobs |
| 3 | [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) | API Endpoints, Error Handling, Admin API, Frontend Screens & UX Flows |
| 4 | [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) | Security, Database Seeding, Testing Strategy, Performance, Observability, Implementation Order, Corner Cases, Recommendations, Glossary |

---

## Table of Contents (This File)

1. [Executive Summary](#1-executive-summary)
2. [Domain Model — Entities](#2-domain-model--entities)
3. [Domain Model — Enums & Value Objects](#3-domain-model--enums--value-objects)
4. [Domain Rules & Business Logic](#4-domain-rules--business-logic)

---

## 1. Executive Summary

Phase 3 transforms Velocity Credit from a loan management system into a fully operational lending platform with **real payment processing** and **financial intelligence**. It builds directly on the Phase 2 domain model — specifically the `Loan`, `Emi`, and `Borrower` entities — and introduces two major subsystems:

### What Phase 3 Delivers

| Capability | Description |
|---|---|
| **Razorpay Payment Integration** | End-to-end EMI payment via Razorpay Checkout JS — order creation, client-side checkout, server-side webhook verification, EMI status update |
| **Loan Disbursement** | Fund transfer to borrower's bank account via Razorpay Routes API with UTR tracking |
| **Payment Orchestration** | Step-based pipeline with correlation ID, audit trail, and compensation/rollback for every payment flow |
| **Idempotency** | Three-layer protection against double payments (Razorpay receipt, DB unique constraint, webhook deduplication) |
| **Auto-Debit (e-Mandate)** | Recurring EMI collection via Razorpay Subscriptions API with e-NACH authorization |
| **Payment History & Receipts** | Full payment audit trail with downloadable PDF receipts |
| **Bank Statement Parsing** | Upload CSV, XLS, or PDF bank statements → parse into structured transactions |
| **Transaction Categorisation** | Rule-based engine categorises transactions (Salary, Rent, EMI, Groceries, Utilities, etc.) |
| **Smart Financial Statement** | Aggregated financial profile: income breakdown, expense breakdown, monthly trends, savings rate |
| **Notification System** | Email notifications (SendGrid) for payment confirmations, EMI reminders, overdue alerts |
| **Background Jobs** | Scheduled tasks for EMI status transitions, late fee calculation, overdue detection, EMI reminders |
| **13 New UI Screens** | 7 payment screens + 6 financial analysis screens |

### What Phase 3 Does NOT Include

- AI credit scoring or ML models (Phase 4)
- AI chatbot (Phase 4)
- Admin analytics dashboards with charts (Phase 5)
- Razorpay reconciliation admin screen (Phase 5 — depends on Phase 3 Payment entity)
- 2FA / TOTP (Phase 6)
- User profile management (Phase 6)

### Phase 3 Dependencies on Phase 2

Phase 3 relies on these Phase 2 artifacts being complete and tested:

| Phase 2 Artifact | How Phase 3 Uses It |
|---|---|
| `Loan` entity with `UpdateOutstandingAfterPayment()` | Called after successful EMI payment to update denormalized outstanding fields |
| `Emi` entity with `RecordPayment()` | Called to mark EMI as Paid/PartiallyPaid with payment reference |
| `Emi.CalculateLateFee()` | Used by background job and payment flow to compute overdue penalties |
| `Loan.MarkDisbursed()` | Called after successful Razorpay Routes disbursement transfer |
| `IUnitOfWork` with transaction support | Wraps payment recording in atomic transactions |
| `IDocumentStorageService` | Reused for bank statement file storage |
| `BaseEntity` (audit, soft-delete, concurrency) | All new entities inherit these capabilities |
| `AuditLogEntity` | Used for `PaymentStatusHistory` (append-only, no soft-delete) |
| `ICurrentUser` | Identifies the authenticated borrower making a payment |
| Existing controllers, DTOs, `ApiResponse<T>` | New controllers follow identical patterns |

### Existing Patterns to Follow

All new code must follow the established conventions from Phase 1 and Phase 2:

| Pattern | Convention | Reference |
|---|---|---|
| Entity base class | Extend `BaseEntity` (inherits `IAuditable`, `ISoftDeletable`, `RowVersion`) | `Domain/Common/BaseEntity.cs` |
| Audit log entity | Extend `AuditLogEntity` for append-only history tables | `Domain/Common/AuditLogEntity.cs` |
| Repository | Interface in `Application/Abstractions/`, implementation in `Infrastructure/Repositories/` | `ILoanRepository`, `LoanRepository` |
| Unit of Work | Add new repository properties to `IUnitOfWork` and `UnitOfWork` | `IUnitOfWork.cs`, `UnitOfWork.cs` |
| CQRS | Commands return `Result<T>`; Queries return DTOs | `Lending/Commands/`, `Lending/Queries/` |
| Validation | `AbstractValidator<TCommand>` per command, auto-discovered | `CreateBorrowerCommandValidator.cs` |
| Controller | `[ApiController]` + `[Route("api/v{version:apiVersion}/[controller]")]` + `IMediator` | `LoansController.cs` |
| DTOs | Separate request/response classes in `VelocityCredit.Contracts` | `LoanContracts.cs` |
| API Response | Wrap all responses in `ApiResponse<T>` | `ApiResponse.cs` |
| Tests | Unit: Moq + FluentAssertions + AutoFixture. Integration: Testcontainers + Respawn | `tests/` |
| Money rounding | Use `MoneyConstants.Round()` for all monetary calculations | `Domain/Common/MoneyConstants.cs` |

---

## 2. Domain Model — Entities

All new entities reside in `VelocityCredit.Domain/Entities/`. Payment entities go in `Entities/Payments/` and analytics entities go in `Entities/Analytics/`.

### 2.1 Payment

**Purpose:** Represents a single payment transaction — from initiation through Razorpay to final settlement. Links a Razorpay payment to a specific EMI (or to a foreclosure/disbursement). This is the **core new entity** of Phase 3.

**File:** `Domain/Entities/Payments/Payment.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanId` | `Guid` | Required, FK → `Loan.Id` | The loan this payment is associated with |
| `EmiId` | `Guid?` | Nullable, FK → `Emi.Id` | Null for disbursements and foreclosure payments |
| `BorrowerId` | `Guid` | Required, FK → `Borrower.Id` | The borrower who initiated the payment |
| `PaymentNumber` | `string` | Required, MaxLength(30), Unique | Format: `VCP-{YYYYMMDD}-{sequence}` (e.g., `VCP-20260412-00001`) |
| `Amount` | `decimal` | Required, > 0, Precision(18,2) | Total payment amount including any late fees |
| `Currency` | `string` | Required, MaxLength(3), Default "INR" | ISO 4217 currency code |
| `PaymentType` | `PaymentType` (enum) | Required | EmiPayment, Foreclosure, Disbursement, Refund |
| `PaymentMethod` | `string?` | MaxLength(30) | From Razorpay: "card", "upi", "netbanking", "wallet", "emi" |
| `PaymentMethodDetail` | `string?` | MaxLength(100) | From Razorpay: bank name, card network, UPI VPA (masked) |
| `Status` | `PaymentStatus` (enum) | Required | Initiated, Processing, Captured, Failed, Refunded |
| `RazorpayOrderId` | `string?` | MaxLength(50), Unique (filtered: non-null) | Razorpay `order_id` (e.g., `order_Abc123xyz`) |
| `RazorpayPaymentId` | `string?` | MaxLength(50), Unique (filtered: non-null) | Razorpay `payment_id` — the definitive payment identifier |
| `RazorpaySignature` | `string?` | MaxLength(256) | HMAC-SHA256 signature from Razorpay — stored for audit, never exposed via API |
| `Receipt` | `string` | Required, MaxLength(100), Unique | Idempotency key: `"vc-emi-{loanId}-{installmentNumber}"` or `"vc-fc-{loanId}"` |
| `FailureReason` | `string?` | MaxLength(500) | Razorpay error description on failure |
| `RefundId` | `string?` | MaxLength(50) | Razorpay refund ID if payment was refunded |
| `RefundAmount` | `decimal?` | Precision(18,2) | Partial or full refund amount |
| `RefundedAt` | `DateTime?` | | Timestamp of refund |
| `GatewayFee` | `decimal?` | Precision(18,4) | Razorpay processing fee (for reconciliation) |
| `GatewayTax` | `decimal?` | Precision(18,4) | GST on Razorpay fee |
| `OrchestrationAudit` | `string?` | MaxLength(4000), JSON | Serialised `PaymentOrchestrationContext` audit trail |
| `InitiatedAt` | `DateTime` | Required | When the payment flow started |
| `CapturedAt` | `DateTime?` | | When Razorpay confirmed capture |
| `SettledAt` | `DateTime?` | | When funds settled to merchant account |
| `ReconciliationStatus` | `ReconciliationStatus` (enum) | Default: Pending | Pending, Matched, Unmatched, ManuallyVerified |
| `ReconciliationNotes` | `string?` | MaxLength(500) | Admin notes during reconciliation |
| `CorrelationId` | `Guid` | Required, Default: `Guid.NewGuid()` | End-to-end tracing ID for the payment flow |

**Navigation Properties:**
- `Loan` → Parent loan
- `Emi` → Associated EMI (nullable — disbursements have no EMI)
- `Borrower` → Payment initiator
- `StatusHistory` → `ICollection<PaymentStatusHistory>` — append-only audit log

**Domain Methods:**

```
MarkAsProcessing(razorpayOrderId)
  Precondition: Status == Initiated
  Action: Status → Processing, set RazorpayOrderId
  Corner case: If already Processing, throw (indicates duplicate order creation)

MarkAsCaptured(razorpayPaymentId, razorpaySignature, paymentMethod, paymentMethodDetail, capturedAt)
  Precondition: Status == Processing
  Action: Status → Captured, set all Razorpay fields, CapturedAt
  Corner case: If RazorpayPaymentId already set and matches → idempotent no-op (return without error)
               If RazorpayPaymentId already set and differs → throw (data corruption)

MarkAsFailed(failureReason)
  Precondition: Status == Processing OR Status == Initiated
  Action: Status → Failed, set FailureReason
  Corner case: If already Failed, ignore (Razorpay may send multiple failure webhooks)

Refund(refundId, refundAmount, refundedAt)
  Precondition: Status == Captured
  Action: Status → Refunded, set refund fields
  Validation: refundAmount <= Amount (partial refund allowed)
  Corner case: Refund on already-refunded payment → throw

SetReconciliation(status, notes)
  Action: Update ReconciliationStatus and ReconciliationNotes
  Precondition: Status == Captured or Status == Refunded

SetOrchestrationAudit(json)
  Action: Store serialised audit trail
```

**State Machine:**
```
Initiated → Processing → Captured → Refunded
                       → Failed
Initiated → Failed  (e.g., order creation succeeded but user abandoned checkout — expired)
```

**Corner Cases:**
- **Razorpay sends `payment.captured` before client-side verify callback:** This is normal. The webhook is authoritative — process it. The client verify endpoint becomes a no-op if payment is already Captured.
- **Razorpay sends duplicate webhooks:** Check `RazorpayPaymentId` — if already recorded, return 200 OK immediately without processing.
- **Payment captured but DB update fails:** Razorpay will retry the webhook up to 5 times. The idempotent handler will succeed on retry. If all retries fail, the Payment record stays in Processing state — the daily reconciliation job will detect and alert admin.
- **User closes browser during checkout:** Razorpay order expires after 15 minutes. A background job marks Initiated payments older than 20 minutes as Failed (with reason "Order expired — user abandoned checkout").

---

### 2.2 PaymentStatusHistory

**Purpose:** Immutable audit trail for every payment status transition. Append-only — no updates, no soft-deletes.

**File:** `Domain/Entities/Payments/PaymentStatusHistory.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `PaymentId` | `Guid` | Required, FK → `Payment.Id` | |
| `FromStatus` | `PaymentStatus` | Required | Previous status |
| `ToStatus` | `PaymentStatus` | Required | New status |
| `ChangedBy` | `string` | Required, MaxLength(100) | User ID (Guid string), "System", or "Razorpay-Webhook" |
| `ChangedAt` | `DateTime` | Required | Timestamp of transition |
| `Notes` | `string?` | MaxLength(500) | Context (e.g., Razorpay error code, webhook event type) |

**Base Class:** Extends `AuditLogEntity` (NOT `BaseEntity`) — inherits `Id` and `CreatedAtUtc` only. No soft delete, no RowVersion, no modification tracking.

---

### 2.3 DisbursementTransfer

**Purpose:** Tracks the fund transfer from Velocity Credit to the borrower's bank account via Razorpay Routes API. Separate from Payment because disbursement is an outbound transfer (platform → borrower), whereas Payment is an inbound collection (borrower → platform).

**File:** `Domain/Entities/Payments/DisbursementTransfer.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanId` | `Guid` | Required, FK → `Loan.Id`, Unique | One disbursement per loan |
| `BorrowerId` | `Guid` | Required, FK → `Borrower.Id` | Recipient |
| `Amount` | `decimal` | Required, > 0, Precision(18,2) | Disbursement amount (equals `Loan.DisbursedAmount`) |
| `Status` | `DisbursementStatus` (enum) | Required | Initiated, Processing, Completed, Failed, Reversed |
| `RazorpayTransferId` | `string?` | MaxLength(50) | Razorpay Routes transfer ID |
| `RazorpayPayoutId` | `string?` | MaxLength(50) | Razorpay Payout ID (alternative to Routes) |
| `UtrNumber` | `string?` | MaxLength(30) | Universal Transaction Reference — bank settlement proof |
| `BeneficiaryName` | `string` | Required, MaxLength(200) | Account holder name (from Borrower) |
| `BeneficiaryAccountNumber` | `string` | Required, MaxLength(20) | Masked in API responses: `XXXX1234` |
| `BeneficiaryIfsc` | `string` | Required, MaxLength(11) | IFSC code for bank transfer |
| `FailureReason` | `string?` | MaxLength(500) | Razorpay error on failure |
| `InitiatedAt` | `DateTime` | Required | When admin triggered disbursement |
| `CompletedAt` | `DateTime?` | | When bank confirmed credit |
| `InitiatedBy` | `string` | Required, MaxLength(100) | Admin user ID who triggered disbursement |

**Navigation Properties:**
- `Loan` → Parent loan
- `Borrower` → Recipient

**Domain Methods:**
```
MarkAsProcessing(razorpayTransferId)
  Precondition: Status == Initiated
  Action: Status → Processing

MarkAsCompleted(utrNumber, completedAt)
  Precondition: Status == Processing
  Action: Status → Completed, set UTR and timestamp

MarkAsFailed(reason)
  Precondition: Status == Initiated OR Processing
  Action: Status → Failed

Reverse(reason)
  Precondition: Status == Completed
  Action: Status → Reversed (rare — bank reversal)
```

**Corner Cases:**
- **Disbursement fails after loan marked Active:** Loan.Status should revert to PendingDisbursement. The `DisburseLoanCommandHandler` wraps both operations in a transaction.
- **Bank account details are incorrect:** Razorpay Routes validates IFSC and account. If invalid, transfer fails immediately — admin must update borrower details and retry.
- **UTR not available immediately:** Razorpay may return transfer as "processing" without UTR. A background job polls Razorpay API every 30 minutes for pending transfers until UTR is available or transfer fails.

---

### 2.4 AutoDebitMandate

**Purpose:** Represents an e-NACH mandate (Standing Instruction) for automatic EMI deduction via Razorpay Subscriptions API.

**File:** `Domain/Entities/Payments/AutoDebitMandate.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `LoanId` | `Guid` | Required, FK → `Loan.Id` | One active mandate per loan at a time |
| `BorrowerId` | `Guid` | Required, FK → `Borrower.Id` | Account holder |
| `Status` | `MandateStatus` (enum) | Required | Created, Authenticated, Active, Paused, Cancelled, Expired |
| `RazorpaySubscriptionId` | `string?` | MaxLength(50) | Razorpay subscription ID |
| `RazorpayCustomerId` | `string?` | MaxLength(50) | Razorpay customer ID (created during mandate setup) |
| `MaxAmount` | `decimal` | Required, Precision(18,2) | Maximum debit amount per cycle (set to EMI + buffer for late fees) |
| `Frequency` | `string` | Required, Default "monthly" | Billing frequency |
| `AuthType` | `string?` | MaxLength(30) | "emandate", "nach", "upi_autopay" |
| `BankAccountLast4` | `string?` | MaxLength(4) | Last 4 digits of linked bank account |
| `AuthenticatedAt` | `DateTime?` | | When borrower completed e-mandate authorization |
| `ActivatedAt` | `DateTime?` | | When first debit cycle started |
| `CancelledAt` | `DateTime?` | | When mandate was cancelled (by user or system) |
| `CancellationReason` | `string?` | MaxLength(200) | Reason for cancellation |
| `NextDebitDate` | `DateOnly?` | | Next scheduled auto-debit date |

**Navigation Properties:**
- `Loan` → Associated loan
- `Borrower` → Account holder

**Domain Methods:**
```
Authenticate(razorpaySubscriptionId, razorpayCustomerId, authType, bankAccountLast4, authenticatedAt)
  Precondition: Status == Created
  Action: Status → Authenticated

Activate(activatedAt, nextDebitDate)
  Precondition: Status == Authenticated
  Action: Status → Active

Pause()
  Precondition: Status == Active
  Action: Status → Paused

Resume(nextDebitDate)
  Precondition: Status == Paused
  Action: Status → Active

Cancel(reason, cancelledAt)
  Precondition: Status is NOT already Cancelled or Expired
  Action: Status → Cancelled

Expire()
  Precondition: Status == Active or Paused
  Action: Status → Expired (when loan is closed)
```

**Corner Cases:**
- **Loan closed while mandate is active:** Automatically cancel mandate when `Loan.Status` transitions to `Closed`. Done via domain event or explicit call in `CompleteForeclosureCommandHandler` and payment completion handler.
- **Auto-debit amount less than EMI + late fee:** Set `MaxAmount` to `EmiAmount * 1.1` (10% buffer). If actual amount exceeds max, auto-debit fails — send notification to pay manually.
- **Bank rejects auto-debit (insufficient funds):** Razorpay sends `subscription.charged` with failure. Mark EMI as still Due, send notification, increment retry counter. Razorpay retries up to 3 times.

---

### 2.5 TransactionLog

**Purpose:** Represents an uploaded bank statement file. Tracks upload, parsing status, and links to extracted transaction records.

**File:** `Domain/Entities/Analytics/TransactionLog.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `UserId` | `Guid` | Required, FK → `ApplicationUser.Id` | Uploader (Borrower or Admin) |
| `BorrowerId` | `Guid?` | Nullable, FK → `Borrower.Id` | Null if user hasn't completed borrower onboarding yet |
| `FileName` | `string` | Required, MaxLength(255) | Original file name (for display only) |
| `StoredFileName` | `string` | Required, MaxLength(255) | UUID-based stored name (security — never expose original name) |
| `ContentType` | `string` | Required, MaxLength(100) | Detected MIME type |
| `FileSizeBytes` | `long` | Required, > 0 | File size in bytes |
| `StoragePath` | `string` | Required, MaxLength(500) | Relative path in document storage |
| `FileFormat` | `FileFormat` (enum) | Required | Csv, Xlsx, Xls, Pdf |
| `BankName` | `string?` | MaxLength(100) | Auto-detected or user-specified bank |
| `AccountNumberLast4` | `string?` | MaxLength(4) | Last 4 digits from statement (if parseable) |
| `ParseStatus` | `ParseStatus` (enum) | Required, Default: Pending | Pending, Parsing, Parsed, PartiallyParsed, Failed |
| `ParsedAt` | `DateTime?` | | Timestamp when parsing completed |
| `RecordCount` | `int` | Default: 0 | Number of transactions extracted |
| `ParseErrors` | `string?` | MaxLength(4000), JSON | Array of parse error details |
| `ParseDurationMs` | `long?` | | Time taken to parse (for performance monitoring) |

**Navigation Properties:**
- `TransactionRecords` → `ICollection<TransactionRecord>` — extracted transactions
- `FinancialStatement` → Generated financial summary (nullable — only exists after successful parse)

**Domain Methods:**
```
StartParsing()
  Precondition: ParseStatus == Pending
  Action: ParseStatus → Parsing

CompleteParsing(recordCount, parsedAt, durationMs)
  Precondition: ParseStatus == Parsing
  Action: ParseStatus → Parsed, set counts and timing

CompleteWithErrors(recordCount, errors, parsedAt, durationMs)
  Precondition: ParseStatus == Parsing
  Action: ParseStatus → PartiallyParsed, store error JSON

FailParsing(errors, parsedAt)
  Precondition: ParseStatus == Parsing
  Action: ParseStatus → Failed, store errors
```

**Corner Cases:**
- **File is empty (0 records extracted):** Mark as Parsed with RecordCount = 0. Show user message "No transactions found in file."
- **File has some unparseable rows:** Mark as PartiallyParsed, store error details, return successful records. Show user "X of Y rows parsed successfully, Z rows had errors."
- **Duplicate upload of same file:** Allow it — user may upload same statement from different time periods with similar names. De-duplication by content hash is a future enhancement.
- **Very large file (>10,000 rows):** Process in batches of 1,000 within the parser. Reject files over 10MB upfront.

---

### 2.6 TransactionRecord

**Purpose:** A single parsed transaction from a bank statement. Normalised into a consistent format regardless of source bank or file type.

**File:** `Domain/Entities/Analytics/TransactionRecord.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `TransactionLogId` | `Guid` | Required, FK → `TransactionLog.Id` | Parent upload |
| `RowNumber` | `int` | Required | Row number in original file (for error reporting) |
| `TransactionDate` | `DateOnly` | Required | Transaction date |
| `Description` | `string` | Required, MaxLength(500) | Raw transaction description from bank |
| `Amount` | `decimal` | Required, > 0, Precision(18,2) | Absolute amount (always positive) |
| `TransactionType` | `TransactionType` (enum) | Required | Credit, Debit |
| `RunningBalance` | `decimal?` | Precision(18,2) | Running balance (if available in statement) |
| `Category` | `string` | Required, MaxLength(50) | Assigned by categorisation engine |
| `SubCategory` | `string?` | MaxLength(50) | Finer-grained category (e.g., "Swiggy" under "Groceries") |
| `CategoryConfidence` | `decimal` | Default: 1.0, Range 0-1 | 1.0 for keyword match, lower for fuzzy matches |
| `IsRecurring` | `bool` | Default: false | Detected by recurrence pattern analysis |
| `RecurrencePattern` | `string?` | MaxLength(50) | "Monthly", "Weekly", etc. (if recurring) |
| `ReferenceNumber` | `string?` | MaxLength(50) | UTR, cheque number, or UPI reference from description |
| `UserCategoryOverride` | `string?` | MaxLength(50) | If user manually re-categorised this transaction |

**Navigation Properties:**
- `TransactionLog` → Parent upload

**Domain Methods:**
```
OverrideCategory(newCategory, newSubCategory)
  Action: Set UserCategoryOverride, keep original Category for audit
  Note: UserCategoryOverride takes precedence in all aggregations

GetEffectiveCategory()
  Returns: UserCategoryOverride ?? Category
```

**Corner Cases:**
- **Amount is ambiguous (credit or debit column missing):** Parser must determine from column position. If indeterminate, default to Debit and flag in ParseErrors.
- **Description is empty:** Set to "[No Description]". Category = "Other".
- **Date format varies within same file:** Parser normalises all dates. If unparseable, skip row and record in ParseErrors.

---

### 2.7 FinancialStatement

**Purpose:** Aggregated financial summary generated from parsed transactions. The core output of the Log Analyzer feature — used for borrower dashboards and (in Phase 4) as input to AI credit scoring.

**File:** `Domain/Entities/Analytics/FinancialStatement.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `TransactionLogId` | `Guid` | Required, FK → `TransactionLog.Id`, Unique | One statement per upload |
| `UserId` | `Guid` | Required | Statement owner |
| `BorrowerId` | `Guid?` | Nullable, FK → `Borrower.Id` | Links to borrower profile if available |
| `PeriodStart` | `DateOnly` | Required | Earliest transaction date |
| `PeriodEnd` | `DateOnly` | Required | Latest transaction date |
| `TotalIncome` | `decimal` | Precision(18,2) | Sum of all Credit transactions |
| `TotalExpenses` | `decimal` | Precision(18,2) | Sum of all Debit transactions |
| `NetSavings` | `decimal` | Precision(18,2) | TotalIncome - TotalExpenses |
| `SavingsRate` | `decimal` | Precision(5,2) | (NetSavings / TotalIncome) × 100 |
| `AverageMonthlyIncome` | `decimal` | Precision(18,2) | TotalIncome / number of months in period |
| `AverageMonthlyExpenses` | `decimal` | Precision(18,2) | TotalExpenses / number of months in period |
| `IncomeBreakdown` | `string` | Required, JSON, MaxLength(4000) | `{ "Salary": 150000, "Freelance": 30000, ... }` |
| `ExpenseBreakdown` | `string` | Required, JSON, MaxLength(4000) | `{ "Rent": 25000, "EMI": 15000, "Groceries": 8000, ... }` |
| `MonthlyTrends` | `string` | Required, JSON, MaxLength(8000) | `[{ "month": "2026-01", "income": 50000, "expense": 35000 }, ...]` |
| `TopExpenseCategories` | `string` | Required, JSON, MaxLength(2000) | Top 5 expense categories by amount |
| `IncomeStabilityScore` | `decimal?` | Precision(5,2), Range 0-100 | Standard deviation-based score: high = stable income |
| `RecurringExpenseTotal` | `decimal?` | Precision(18,2) | Sum of all detected recurring expenses (EMIs, rent, subscriptions) |
| `TransactionCount` | `int` | Required | Total transactions analysed |
| `GeneratedAt` | `DateTime` | Required | When this statement was generated |

**Navigation Properties:**
- `TransactionLog` → Source upload

**Domain Methods:**
```
static Generate(transactions: IReadOnlyList<TransactionRecord>, userId, borrowerId, transactionLogId)
  Factory method that:
  1. Calculates period start/end from transaction dates
  2. Sums income (Credit) and expenses (Debit) — using GetEffectiveCategory()
  3. Groups by category for breakdowns (JSON serialised)
  4. Groups by month for trends
  5. Calculates savings rate (handle divide-by-zero: if income = 0, savings rate = 0)
  6. Calculates income stability (coefficient of variation of monthly incomes)
  7. Sums recurring expenses
  Returns: FinancialStatement entity

Regenerate(transactions)
  Recalculates all aggregations (called when user overrides transaction categories)
```

**Corner Cases:**
- **Single month of data:** MonthlyTrends has one entry. AverageMonthlyIncome = TotalIncome. IncomeStabilityScore = null (insufficient data).
- **No income transactions:** TotalIncome = 0, SavingsRate = 0 (not -100% or infinity). Show warning "No income detected."
- **Transfers between own accounts:** Categorised as "Transfer" — excluded from both income and expense totals to avoid double-counting.

---

### 2.8 Notification

**Purpose:** Queued notification record for email/SMS delivery. Provides audit trail and retry capability for failed deliveries.

**File:** `Domain/Entities/Notifications/Notification.cs`

| Property | Type | Constraints | Notes |
|---|---|---|---|
| `UserId` | `Guid` | Required | Notification recipient |
| `Channel` | `NotificationChannel` (enum) | Required | Email, Sms, InApp |
| `Type` | `NotificationType` (enum) | Required | PaymentConfirmation, EmiReminder, OverdueAlert, DisbursementConfirmation, etc. |
| `Subject` | `string?` | MaxLength(200) | Email subject line (null for SMS/InApp) |
| `Body` | `string` | Required, MaxLength(4000) | Notification content (HTML for email, plain text for SMS) |
| `Recipient` | `string` | Required, MaxLength(200) | Email address or phone number |
| `Status` | `NotificationStatus` (enum) | Required, Default: Queued | Queued, Sending, Sent, Failed |
| `ExternalId` | `string?` | MaxLength(100) | SendGrid message ID or SMS provider ID |
| `FailureReason` | `string?` | MaxLength(500) | Error message on failure |
| `RetryCount` | `int` | Default: 0 | Number of delivery attempts |
| `MaxRetries` | `int` | Default: 3 | Maximum retries before marking as permanently failed |
| `SentAt` | `DateTime?` | | When successfully delivered |
| `ScheduledFor` | `DateTime?` | | For scheduled notifications (e.g., EMI reminder 3 days before due date) |
| `RelatedEntityType` | `string?` | MaxLength(50) | "Payment", "Loan", "Emi" — for linking |
| `RelatedEntityId` | `Guid?` | | ID of the related entity |

**Domain Methods:**
```
MarkAsSending()
  Precondition: Status == Queued or (Status == Failed AND RetryCount < MaxRetries)
  Action: Status → Sending, RetryCount++

MarkAsSent(externalId, sentAt)
  Precondition: Status == Sending
  Action: Status → Sent

MarkAsFailed(reason)
  Precondition: Status == Sending
  Action: Status → Failed if RetryCount < MaxRetries, else stays Failed permanently
```

---

## 3. Domain Model — Enums & Value Objects

### 3.1 New Enums

All enums reside in `VelocityCredit.Domain/Enums/`.

#### PaymentStatus
```
Initiated = 0      // Order created, awaiting user checkout
Processing = 1     // Razorpay order submitted, awaiting capture
Captured = 2       // Payment successfully captured
Failed = 3         // Payment failed or expired
Refunded = 4       // Full or partial refund processed
```

#### PaymentType
```
EmiPayment = 0     // Regular EMI payment
Foreclosure = 1    // Early loan closure payment
Disbursement = 2   // Outbound transfer to borrower (tracked via DisbursementTransfer but referenced here for Payment type)
Refund = 3         // Refund to borrower
```

#### DisbursementStatus
```
Initiated = 0      // Admin triggered disbursement
Processing = 1     // Transfer submitted to Razorpay Routes
Completed = 2      // Bank confirmed credit (UTR received)
Failed = 3         // Transfer failed
Reversed = 4       // Bank reversed the credit (rare)
```

#### MandateStatus
```
Created = 0        // Mandate created, awaiting user authorization
Authenticated = 1  // User completed e-mandate auth (OTP/debit)
Active = 2         // Mandate is live — auto-debits will occur
Paused = 3         // Temporarily suspended
Cancelled = 4      // Permanently cancelled (by user or system)
Expired = 5        // Mandate expired (loan closed)
```

#### ReconciliationStatus
```
Pending = 0        // Not yet reconciled
Matched = 1        // Payment matches Razorpay settlement
Unmatched = 2      // Mismatch detected
ManuallyVerified = 3  // Admin verified manually
```

#### ParseStatus
```
Pending = 0        // File uploaded, parsing not started
Parsing = 1        // Parser is processing
Parsed = 2         // All rows parsed successfully
PartiallyParsed = 3  // Some rows parsed, some failed
Failed = 4         // Parsing failed entirely
```

#### FileFormat
```
Csv = 0
Xlsx = 1
Xls = 2
Pdf = 3
```

#### TransactionType
```
Credit = 0         // Money in (income)
Debit = 1          // Money out (expense)
```

#### NotificationChannel
```
Email = 0
Sms = 1
InApp = 2
```

#### NotificationType
```
PaymentConfirmation = 0
PaymentFailed = 1
EmiReminder = 2         // 3 days before due date
OverdueAlert = 3        // Day after due date
DisbursementConfirmation = 4
LoanClosed = 5
AutoDebitSetup = 6
AutoDebitFailed = 7
StatementParsed = 8
```

#### NotificationStatus
```
Queued = 0
Sending = 1
Sent = 2
Failed = 3
```

### 3.2 New Value Objects

#### PaymentOrchestrationContext

**File:** `Domain/ValueObjects/PaymentOrchestrationContext.cs`

**Purpose:** Tracks correlation, current step, and audit trail for a payment flow. Passed through the `RecordEmiPaymentCommandHandler` pipeline. Serialised to JSON and stored in `Payment.OrchestrationAudit`.

```csharp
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

    public void SetAttribute(string key, object value) => Attributes[key] = value;

    public T? GetAttribute<T>(string key)
        => Attributes.TryGetValue(key, out var val) && val is T typed ? typed : default;
}

public record AuditEntry(string Step, DateTimeOffset Timestamp);
```

**Steps tracked:**
1. `Validate` — Loan/EMI status checks
2. `CreateOrder` — Razorpay order creation
3. `AwaitCheckout` — User payment (client-side)
4. `WebhookReceived` — Razorpay callback
5. `SignatureVerified` — HMAC validation
6. `Deduplicated` — Idempotency check
7. `EmiUpdated` — EMI marked as Paid
8. `LoanUpdated` — Outstanding recalculated
9. `NotificationQueued` — Confirmation email/SMS queued
10. `Completed` — Full pipeline done

#### EmiPaymentRequest

**File:** `Domain/ValueObjects/EmiPaymentRequest.cs`

**Purpose:** Immutable value object representing a validated request to pay an EMI. Passed between handler steps.

```
Properties:
  LoanId: Guid
  EmiId: Guid
  BorrowerId: Guid
  Amount: decimal     // EMI TotalAmount + LateFee
  InstallmentNumber: int
  Receipt: string     // "vc-emi-{loanId}-{installmentNumber}"
```

---

## 4. Domain Rules & Business Logic

### 4.1 Payment Status State Machine

```
         ┌─────────────┐
         │  Initiated   │
         └──────┬───────┘
                │
        ┌───────▼───────┐
        │  Processing   │
        └───┬───────┬───┘
            │       │
    ┌───────▼──┐  ┌─▼───────┐
    │ Captured │  │  Failed  │
    └────┬─────┘  └─────────┘
         │
    ┌────▼─────┐
    │ Refunded │
    └──────────┘
```

**Allowed transitions:**

| From | To | Trigger |
|---|---|---|
| Initiated | Processing | Razorpay order created successfully |
| Initiated | Failed | Order creation failed, or order expired (user abandoned) |
| Processing | Captured | Razorpay `payment.captured` webhook |
| Processing | Failed | Razorpay `payment.failed` webhook |
| Captured | Refunded | Admin initiates refund via Razorpay Refund API |

**Disallowed transitions (throw `InvalidOperationException`):**

| From | To | Reason |
|---|---|---|
| Failed | Any | Terminal state — user must start a new payment |
| Refunded | Any | Terminal state |
| Captured | Failed | Cannot fail a captured payment (use Refund instead) |
| Processing | Initiated | Cannot revert to Initiated |

### 4.2 Payment Orchestration Pipeline

The end-to-end flow when a borrower pays an EMI:

```
Step 1: Validate (RecordEmiPaymentCommandValidator)
  ├── Loan must exist and Status == Active
  ├── EMI must exist and Status ∈ {Due, Overdue, PartiallyPaid}
  ├── Amount must equal EMI.TotalAmount + EMI.LateFee - EMI.PaidAmount
  ├── Borrower must own the loan
  └── No existing Payment with Status ∈ {Initiated, Processing} for same EMI (prevent concurrent payments)

Step 2: Create Payment Record (DB)
  ├── Generate PaymentNumber (VCP-{date}-{seq})
  ├── Generate Receipt = "vc-emi-{loanId}-{installmentNumber}"
  ├── Status = Initiated
  └── Save Payment entity

Step 3: Create Razorpay Order (IRazorpayService)
  ├── Call Razorpay Orders API: amount (in paise), currency "INR", receipt, notes
  ├── Update Payment.RazorpayOrderId
  ├── Update Payment.Status → Processing
  └── Return order_id + payment_id to client

Step 4: Client Checkout (Blazor UI)
  ├── Display Razorpay Checkout JS popup with order_id
  ├── User completes payment (card/UPI/netbanking)
  └── Razorpay returns razorpay_payment_id + razorpay_signature to callback

Step 5: Client Verification (POST /payments/verify)
  ├── Verify signature: HMAC-SHA256(order_id + "|" + payment_id, KeySecret)
  ├── If valid → return success to UI (UI shows success page)
  └── If invalid → log security alert, return error

Step 6: Webhook Processing (POST /payments/webhook — AUTHORITATIVE)
  ├── Validate X-Razorpay-Signature header: HMAC-SHA256(request_body, WebhookSecret)
  ├── Parse event type: payment.captured, payment.failed, subscription.charged
  ├── Deduplicate: check if RazorpayPaymentId already exists → if yes, return 200
  ├── For payment.captured:
  │     ├── Find Payment by RazorpayOrderId
  │     ├── Update Payment: Status → Captured, set RazorpayPaymentId, paymentMethod, etc.
  │     ├── Call EMI.RecordPayment(amount, razorpayPaymentId, capturedAt)
  │     ├── Call Loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent)
  │     ├── Update Loan.NextEmiDueDate (find next unpaid EMI)
  │     ├── If all EMIs paid → Loan auto-closes (handled in UpdateOutstandingAfterPayment)
  │     ├── Queue PaymentConfirmation notification
  │     └── Store PaymentOrchestrationContext audit trail
  └── For payment.failed:
        ├── Find Payment by RazorpayOrderId
        ├── Update Payment: Status → Failed, set FailureReason
        └── Queue PaymentFailed notification

Step 7: Completion
  └── Return 200 to Razorpay webhook (must respond within 5 seconds)
```

### 4.3 Razorpay Signature Verification

**Two different signatures are verified:**

| Context | Signature Header | Algorithm | Signed Data | Secret Key |
|---|---|---|---|---|
| **Client-side verify** (POST /payments/verify) | N/A (in request body) | HMAC-SHA256 | `{order_id}\|{razorpay_payment_id}` | `Razorpay:KeySecret` |
| **Webhook** (POST /payments/webhook) | `X-Razorpay-Signature` | HMAC-SHA256 | Raw request body (JSON string) | `Razorpay:WebhookSecret` |

**Implementation:**
```
ComputeHmacSha256(data: string, secret: string) → string
  1. Convert secret to byte[] using UTF-8
  2. Create HMACSHA256 with secret bytes
  3. Compute hash of data bytes (UTF-8)
  4. Convert hash to lowercase hex string
  5. Compare with provided signature using constant-time comparison (CryptographicOperations.FixedTimeEquals)
```

> **Security Note:** ALWAYS use constant-time comparison to prevent timing attacks. Never use `==` or `string.Equals()` for signature comparison.

### 4.4 Idempotency — Three Layers

| Layer | Mechanism | Implementation |
|---|---|---|
| **Layer 1: Razorpay Receipt** | Receipt field = `"vc-emi-{loanId}-{installmentNumber}"`. Razorpay rejects duplicate orders with same receipt. | Set in `IRazorpayService.CreateOrderAsync()` |
| **Layer 2: DB Unique Constraint** | `UNIQUE INDEX IX_Payment_RazorpayPaymentId ON Payment(RazorpayPaymentId) WHERE RazorpayPaymentId IS NOT NULL` | EF Core migration |
| **Layer 3: Webhook Deduplication** | Before processing webhook, query `Payment` by `RazorpayPaymentId`. If found with Status == Captured, return 200 immediately. | `RazorpayWebhookHandler` |

### 4.5 Compensation & Rollback Strategy

| Failure Point | System State | Compensation Action |
|---|---|---|
| Razorpay order creation fails | Payment record in Initiated | Mark Payment as Failed. Return error to user — retry allowed. |
| User abandons checkout | Payment in Processing, Razorpay order exists | Razorpay order expires in 15 min. Background job marks stale Initiated/Processing payments as Failed after 20 min. |
| Webhook signature invalid | DB unchanged | Log security alert with IP, reject with 400. No compensation needed. |
| Webhook received, EMI update fails | Razorpay shows "captured", EMI still Due | Payment stays in Processing. Razorpay retries webhook up to 5 times. On each retry, handler re-attempts EMI update. If all retries fail, daily reconciliation detects and alerts admin. |
| EMI marked Paid, notification fails | EMI correctly updated | Non-critical. Log error. Background retry job picks up failed notifications. |
| Disbursement transfer fails | Loan status Active but no money sent | Revert Loan.Status → PendingDisbursement. Admin manually retriggers via `DisburseLoanCommand`. |
| Foreclosure payment captured but loan update fails | Payment recorded, loan still Active | Wrapped in DB transaction — full rollback. Payment stays in Captured, EMIs unchanged. Manual intervention required — admin completes foreclosure. |

### 4.6 Transaction Categorisation Rules

The categorisation engine uses a **priority-ordered keyword matching** approach:

| Priority | Category | Keywords | Type |
|---|---|---|---|
| 1 | Salary Income | salary, payroll, ctc, stipend, wages | Income |
| 2 | Freelance | freelance, consulting, invoice, professional fee | Income |
| 3 | Interest Income | interest credit, int.cr, interest on fd, savings interest | Income |
| 4 | Refund | refund, reversal, cashback | Income |
| 5 | EMI / Loan | emi, loan repay, instalment, home loan, car loan | Expense |
| 6 | Rent | rent, housing, pg, hostel, landlord | Expense |
| 7 | Groceries | swiggy, zomato, bigbasket, blinkit, grocer, dmart, more | Expense |
| 8 | Utilities | electricity, water, broadband, gas, mobile recharge, jio, airtel | Expense |
| 9 | Insurance | insurance, lic, premium, health insurance, term plan | Expense |
| 10 | Fuel | petrol, diesel, fuel, hp, bpcl, iocl | Expense |
| 11 | Education | school, college, university, tuition, coursera, udemy | Expense |
| 12 | Medical | hospital, pharmacy, medical, apollo, doctor, diagnostic | Expense |
| 13 | Shopping | amazon, flipkart, myntra, shopping, retail | Expense |
| 14 | Entertainment | netflix, hotstar, spotify, movie, pvr, inox | Expense |
| 15 | ATM / Cash | atm, cash withdrawal, cash deposit | Expense |
| 16 | Transfer | neft, imps, rtgs, upi, transfer, google pay, phonepe, paytm | Transfer |
| 17 | Other | *(fallback — matches everything)* | Other |

**Matching algorithm:**
1. Convert description to lowercase
2. Iterate rules in priority order
3. First rule whose ANY keyword is a substring of the description wins
4. SubCategory is set to the specific matched keyword (e.g., "swiggy" → Category="Groceries", SubCategory="Swiggy")
5. If "Transfer" is matched, exclude from income AND expense totals in FinancialStatement

**Extensibility:**
- Rules are stored as a static `IReadOnlyList<CategoryRule>` in `TransactionCategorizationEngine` (singleton)
- Future: Load rules from database for admin customisation
- Future: Replace keyword matching with ML.NET text classifier once labelled data exists

### 4.7 Income Stability Score Calculation

```
Given: monthly income values [I₁, I₂, ..., Iₙ] for n months

Mean = (I₁ + I₂ + ... + Iₙ) / n
StdDev = √( Σ(Iᵢ - Mean)² / n )
CoefficientOfVariation (CV) = StdDev / Mean  (0 if Mean == 0)

IncomeStabilityScore = max(0, 100 × (1 - CV))

Interpretation:
  90-100: Very stable (salaried, consistent)
  70-89:  Moderately stable
  50-69:  Variable (freelance, seasonal)
  0-49:   Highly variable (irregular income)

Edge cases:
  - n < 3: Return null (insufficient data for meaningful score)
  - All months have identical income: CV = 0 → Score = 100
  - One month has 0 income: Included in calculation (may indicate job change)
```

### 4.8 Late Fee Integration with Payments

When a borrower pays an overdue EMI, the payment amount must cover **both** the EMI amount and the accumulated late fee:

```
Required Payment = EMI.TotalAmount + EMI.LateFee - EMI.PaidAmount

Where:
  EMI.LateFee = EMI.TotalAmount × (AnnualPenaltyRate / 100 / 365) × max(0, DaysOverdue - GracePeriodDays)

The late fee is recalculated at payment time (not at a fixed point), ensuring the borrower pays the accurate penalty.
```

**Corner case:** If the borrower pays EXACTLY the EMI amount but not the late fee → EMI transitions to `PartiallyPaid`, not `Paid`. The remaining late fee must still be collected.

### 4.9 Disbursement Business Rules

1. **Only approved loans in PendingDisbursement status** can be disbursed
2. **Disbursement must be triggered by an admin** (not automated — regulatory requirement for manual review)
3. **One disbursement per loan** — unique constraint on `DisbursementTransfer.LoanId`
4. **Bank account details must be collected** from borrower during or after KYC (add fields to Borrower entity if not present — see Recommendations)
5. **After successful disbursement:**
   - `DisbursementTransfer.Status` → Completed
   - `Loan.MarkDisbursed(transactionId, disbursedAt)` called
   - `Loan.Status` → Active
   - EMI due dates recalculated from actual disbursement date
   - Notification sent to borrower

---

*Continue to [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) for CQRS handlers, validators, services, and infrastructure.*
