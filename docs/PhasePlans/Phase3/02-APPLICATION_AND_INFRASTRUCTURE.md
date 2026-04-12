# Phase 3: Application & Infrastructure Layer

> **Part 2 of 4** — Covers CQRS Handlers, Validators, Pipeline Behaviours, Repository Interfaces & Implementations, EF Core Configuration, Razorpay Service, Bank Statement Parsers, Notification Service, and Background Jobs.
>
> **Prerequisite:** Read [01-DOMAIN_AND_OVERVIEW.md](01-DOMAIN_AND_OVERVIEW.md) first for entity definitions and domain rules.

---

## Table of Contents

5. [Application Layer — CQRS Handlers](#5-application-layer--cqrs-handlers)
6. [Application Layer — Validators](#6-application-layer--validators)
7. [Application Layer — Pipeline Behaviours](#7-application-layer--pipeline-behaviours)
8. [Infrastructure — Repository Interfaces & Implementations](#8-infrastructure--repository-interfaces--implementations)
9. [Infrastructure — EF Core Configuration & Migrations](#9-infrastructure--ef-core-configuration--migrations)
10. [Infrastructure — Razorpay Integration Service](#10-infrastructure--razorpay-integration-service)
11. [Infrastructure — Bank Statement Parsers](#11-infrastructure--bank-statement-parsers)
12. [Infrastructure — Notification Service](#12-infrastructure--notification-service)
13. [Infrastructure — Background Jobs](#13-infrastructure--background-jobs)

---

## 5. Application Layer — CQRS Handlers

All new handlers reside in `VelocityCredit.Application/`. Payment handlers go in `Payments/Commands/` and `Payments/Queries/`. Analytics handlers go in `Analytics/Commands/` and `Analytics/Queries/`. Notification handlers go in `Notifications/`.

### 5.1 Payment Commands

#### CreatePaymentOrderCommand

- **Input:** `LoanId`, `EmiId`, `Amount`
- **Action:**
  1. Validates loan is Active, EMI is Due/Overdue/PartiallyPaid, amount is correct
  2. Checks no existing Payment with Status ∈ {Initiated, Processing} for this EMI (concurrent payment guard)
  3. Creates Payment entity (Status = Initiated, generates PaymentNumber, Receipt)
  4. Calls `IRazorpayService.CreateOrderAsync()` with amount (in paise), currency, receipt, notes
  5. Updates Payment with RazorpayOrderId, Status → Processing
  6. Saves via UoW transaction
- **Returns:** `Result<PaymentOrderDto>` containing `PaymentId`, `RazorpayOrderId`, `Amount`, `Currency`, `Receipt`, `KeyId` (Razorpay public key for checkout JS)
- **Preconditions:** User is authenticated, user owns the loan
- **Transaction:** Yes — `ITransactionalCommand` marker
- **Corner Cases:**
  - If Razorpay order creation fails, mark Payment as Failed, return error to user
  - If Payment DB save fails after Razorpay order created, Razorpay order expires automatically (15 min) — no compensation needed
  - If user already has an Initiated/Processing payment for this EMI, return 409 Conflict with message "A payment is already in progress for this EMI"

#### VerifyPaymentCommand

- **Input:** `RazorpayOrderId`, `RazorpayPaymentId`, `RazorpaySignature`
- **Action:**
  1. Computes HMAC-SHA256 of `"{orderId}|{paymentId}"` using KeySecret
  2. Compares using constant-time comparison (`CryptographicOperations.FixedTimeEquals`)
  3. If valid, returns success (actual EMI update happens via webhook — this is client confirmation only)
  4. If invalid, logs security alert, returns error
- **Returns:** `Result<PaymentVerificationDto>` with `IsValid`, `PaymentId`
- **Authorization:** Authenticated user
- **Corner Cases:**
  - This endpoint does NOT update EMI or Payment status — that is the webhook's job
  - If the payment is already Captured (webhook arrived first), return success immediately
  - Signature mismatch → log with IP, user agent, RazorpayOrderId for security investigation

#### ProcessWebhookCommand

- **Input:** `RawBody` (string), `SignatureHeader` (string), `EventType` (string)
- **Action (payment.captured):**
  1. Validates webhook signature: HMAC-SHA256 of raw body using WebhookSecret
  2. Parses Razorpay payload → extracts `payment_id`, `order_id`, `amount`, `method`, `bank`, `vpa`, `fee`, `tax`
  3. **Deduplication:** Checks if `RazorpayPaymentId` already exists in Payment table — if yes, returns 200 OK immediately
  4. Finds Payment by `RazorpayOrderId`
  5. Updates Payment: Status → Captured, sets all Razorpay fields, CapturedAt
  6. Records PaymentStatusHistory entry
  7. Finds associated EMI via `Payment.EmiId`
  8. Calls `Emi.RecordPayment(amount, razorpayPaymentId, capturedAt)` — this updates EMI status to Paid/PartiallyPaid
  9. Calls `Loan.UpdateOutstandingAfterPayment(emi.PrincipalComponent, emi.InterestComponent)` — updates denormalized fields
  10. Updates `Loan.NextEmiDueDate` by finding the next unpaid EMI
  11. If `Loan.OutstandingPrincipal <= 0`, loan auto-closes (handled inside `UpdateOutstandingAfterPayment`)
  12. Cancels any active AutoDebitMandate if loan is now closed
  13. Serialises PaymentOrchestrationContext audit trail to `Payment.OrchestrationAudit`
  14. Queues PaymentConfirmation notification
  15. Saves all via UoW transaction
- **Action (payment.failed):**
  1. Validates signature
  2. Finds Payment by `RazorpayOrderId`
  3. Updates Payment: Status → Failed, sets FailureReason from Razorpay error
  4. Records PaymentStatusHistory entry
  5. Queues PaymentFailed notification
- **Action (subscription.charged):**
  1. Validates signature
  2. Processes auto-debit payment (same flow as payment.captured but initiated by Razorpay)
  3. If charge failed → sends AutoDebitFailed notification
- **Returns:** `Result` (always 200 OK to Razorpay on successful processing, even if idempotent skip)
- **Authorization:** None (public endpoint) — signature verification is the only auth
- **Transaction:** Yes — entire DB update is wrapped in a transaction
- **Performance:** Must complete within 5 seconds (Razorpay timeout). All heavy work (notification sending) is queued, not synchronous.
- **Corner Cases:**
  - Invalid signature → return 400, log security alert with full headers and IP
  - Unknown `order_id` → return 200 OK (don't error — could be a Razorpay test event or order from a different system)
  - Amount mismatch between Razorpay and Payment record → log warning, process anyway (Razorpay is authoritative for captured amount)
  - Concurrent webhook processing (Razorpay retry while first is still processing) → DB unique constraint on `RazorpayPaymentId` catches this; catch `DbUpdateException`, return 200

#### InitiateDisbursementCommand (Admin)

- **Input:** `LoanId`, `BeneficiaryAccountNumber`, `BeneficiaryIfsc`, `BeneficiaryName`
- **Action:**
  1. Validates Loan.Status == PendingDisbursement
  2. Creates DisbursementTransfer entity (Status = Initiated)
  3. Calls `IRazorpayService.CreateTransferAsync()` (Razorpay Routes API or Payout API)
  4. Updates DisbursementTransfer: Status → Processing, sets RazorpayTransferId
  5. On success callback / webhook:
     - Updates DisbursementTransfer: Status → Completed, sets UTR
     - Calls `Loan.MarkDisbursed(transferId, disbursedAt)`
     - Recalculates EMI due dates from actual disbursement date
     - Queues DisbursementConfirmation notification
  6. On failure: Mark DisbursementTransfer as Failed with reason
- **Returns:** `Result<DisbursementTransferDto>`
- **Authorization:** Admin role required
- **Transaction:** Yes — loan status update + disbursement record are atomic
- **Corner Cases:**
  - Invalid bank details → Razorpay validates IFSC. Return clear error: "Invalid IFSC code"
  - Duplicate disbursement for same loan → unique constraint on `DisbursementTransfer.LoanId` prevents this

#### SetupAutoDebitCommand

- **Input:** `LoanId`
- **Action:**
  1. Validates Loan is Active, no existing Active mandate for this loan
  2. Calls `IRazorpayService.CreateSubscriptionAsync()` with EMI amount, frequency, total count
  3. Creates AutoDebitMandate entity (Status = Created)
  4. Returns Razorpay subscription link for user to authorize
- **Returns:** `Result<AutoDebitSetupDto>` with `SubscriptionId`, `AuthorizationUrl`
- **Authorization:** User must own the loan
- **Corner Cases:**
  - Loan with 1 EMI remaining → don't allow auto-debit setup (not worth it)
  - User already has a Cancelled mandate → allow new setup

#### CancelAutoDebitCommand

- **Input:** `MandateId`
- **Action:**
  1. Validates mandate belongs to user's loan
  2. Calls `IRazorpayService.CancelSubscriptionAsync()`
  3. Updates mandate: Status → Cancelled
- **Returns:** `Result`
- **Authorization:** User owns the loan

#### InitiateRefundCommand (Admin)

- **Input:** `PaymentId`, `Amount` (optional — full refund if omitted), `Reason`
- **Action:**
  1. Validates Payment.Status == Captured
  2. Validates Amount <= Payment.Amount
  3. Calls `IRazorpayService.CreateRefundAsync()`
  4. Updates Payment: Status → Refunded, sets RefundId, RefundAmount, RefundedAt
  5. Reverses EMI payment: recalculates EMI status back to Due/Overdue
  6. Updates Loan outstanding amounts
  7. Records PaymentStatusHistory
- **Returns:** `Result<PaymentDto>`
- **Authorization:** Admin role required
- **Corner Cases:**
  - Partial refund → EMI becomes PartiallyPaid with remaining amount
  - Loan was auto-closed after this payment → revert loan to Active status

#### CompleteForeclosurePaymentCommand

- **Input:** `LoanId`, `RazorpayPaymentId`, `RazorpaySignature`
- **Action:**
  1. Verifies payment signature
  2. Finds foreclosure Payment by LoanId and PaymentType = Foreclosure
  3. Updates Payment status to Captured
  4. Calls `Loan.CompleteForeclosure(paymentId, timestamp)` — marks remaining EMIs as Waived, closes loan
  5. Cancels active AutoDebitMandate
  6. Queues LoanClosed notification
- **Returns:** `Result<LoanDetailDto>`
- **Transaction:** Yes — all-or-nothing

### 5.2 Analytics Commands

#### UploadTransactionLogCommand

- **Input:** `File` (stream), `FileName`, `ContentType`, `BankName?` (optional)
- **Action:**
  1. Validates file: size ≤ 10MB, extension in {.csv, .xlsx, .xls, .pdf}, magic bytes check
  2. Detects FileFormat from extension/content type
  3. Stores file via `IDocumentStorageService.UploadAsync()`
  4. Creates TransactionLog entity (ParseStatus = Pending)
  5. Resolves appropriate `ITransactionParser` via `TransactionParserResolver`
  6. Calls parser: `ParseAsync(fileStream)` → `IReadOnlyList<RawTransactionRow>`
  7. For each raw row:
     - Normalises date, amount, description
     - Runs through `TransactionCategorizationEngine.Categorise(description)` → category + subcategory
     - Creates TransactionRecord entity
  8. Detects recurring transactions (same description, similar amount, monthly interval)
  9. Updates TransactionLog: ParseStatus → Parsed (or PartiallyParsed if errors)
  10. Generates FinancialStatement via `FinancialStatement.Generate(records, userId, borrowerId, logId)`
  11. Saves all via UoW transaction
- **Returns:** `Result<TransactionLogDto>` with parse summary (record count, errors, statement ID)
- **Authorization:** Authenticated user
- **Transaction:** Yes — file record + all transaction records + financial statement are atomic
- **Corner Cases:**
  - Empty file → ParseStatus = Parsed, RecordCount = 0. Return warning.
  - PDF with no extractable tables → ParseStatus = Failed. Return error: "Could not extract transactions from PDF."
  - Mixed date formats in same file → parser attempts multiple formats per row
  - Very large file (>10,000 rows) → process in batches of 1,000. EF AddRangeAsync for batch insert.

#### OverrideCategoryCommand

- **Input:** `TransactionRecordId`, `NewCategory`, `NewSubCategory?`
- **Action:**
  1. Validates category is in the known list
  2. Calls `TransactionRecord.OverrideCategory(newCategory, newSubCategory)`
  3. Regenerates parent FinancialStatement: `FinancialStatement.Regenerate(allRecords)`
  4. Saves via UoW
- **Returns:** `Result<TransactionRecordDto>`
- **Authorization:** User owns the TransactionLog
- **Corner Cases:**
  - If many overrides, each triggers a regeneration. Consider batching overrides and regenerating once.

### 5.3 Payment Queries

#### GetPaymentHistoryQuery

- **Input:** `LoanId?` (optional — filter by loan), `PageNumber`, `PageSize`, `Status?` (filter)
- **Returns:** `PagedResult<PaymentSummaryDto>`
- **Access:** Owner only (filtered by BorrowerId from JWT)
- **Fields in DTO:** PaymentNumber, Amount, Status, PaymentType, PaymentMethod, CapturedAt, LoanNumber

#### GetPaymentByIdQuery

- **Input:** `PaymentId`
- **Returns:** `PaymentDetailDto` (all payment fields including Razorpay IDs, status history, but NOT RazorpaySignature)
- **Access:** Owner or Admin

#### GetDisbursementStatusQuery

- **Input:** `LoanId`
- **Returns:** `DisbursementTransferDto` (status, UTR, timestamps, beneficiary info — account number masked)
- **Access:** Owner or Admin

#### GetAutoDebitStatusQuery

- **Input:** `LoanId`
- **Returns:** `AutoDebitMandateDto` (status, next debit date, bank info, auth type)
- **Access:** Owner

#### GetPaymentReceiptQuery

- **Input:** `PaymentId`
- **Returns:** `PaymentReceiptDto` (formatted receipt data for PDF generation on client)
- **Access:** Owner
- **Fields:** PaymentNumber, Amount, Date, LoanNumber, EmiInstallmentNumber, PaymentMethod, Status
- **Note:** PDF generation happens client-side in Blazor using a print-friendly component. Server returns structured data only.

### 5.4 Analytics Queries

#### GetTransactionLogsQuery

- **Input:** `PageNumber`, `PageSize`
- **Returns:** `PagedResult<TransactionLogSummaryDto>`
- **Access:** Owner only
- **Fields:** FileName, UploadDate, RecordCount, ParseStatus, BankName

#### GetTransactionRecordsQuery

- **Input:** `TransactionLogId`, `Category?` (filter), `DateFrom?`, `DateTo?`, `Type?` (Credit/Debit), `PageNumber`, `PageSize`
- **Returns:** `PagedResult<TransactionRecordDto>`
- **Access:** Owner only
- **Fields:** Date, Description, Amount, Type, Category, SubCategory, IsRecurring, EffectiveCategory

#### GetFinancialStatementQuery

- **Input:** `TransactionLogId`
- **Returns:** `FinancialStatementDto`
- **Access:** Owner or Admin (for credit assessment)
- **Fields:** Period, Income/Expense totals, Breakdowns (deserialised JSON), MonthlyTrends, SavingsRate, IncomeStabilityScore

#### GetIncomeAnalysisQuery

- **Input:** `TransactionLogId`
- **Returns:** `IncomeAnalysisDto`
- **Derived from:** FinancialStatement — filters income-related data
- **Fields:** TotalIncome, AverageMonthlyIncome, IncomeBreakdown (sources), IncomeStabilityScore, MonthlyIncomeTrend

#### GetExpenseAnalysisQuery

- **Input:** `TransactionLogId`
- **Returns:** `ExpenseAnalysisDto`
- **Derived from:** FinancialStatement — filters expense-related data
- **Fields:** TotalExpenses, AverageMonthlyExpenses, ExpenseBreakdown (categories), TopExpenseCategories, MonthlyExpenseTrend, RecurringExpenseTotal

#### GetSavingsAnalysisQuery

- **Input:** `TransactionLogId`
- **Returns:** `SavingsAnalysisDto`
- **Derived from:** FinancialStatement — computes savings-related metrics
- **Fields:** TotalIncome, TotalExpenses, NetSavings, SavingsRate, MonthlySavingsTrend, SavingsRateCategory ("Excellent" / "Good" / "Needs Improvement")

### 5.5 Notification Commands

#### QueueNotificationCommand (Internal — not exposed via API)

- **Input:** `UserId`, `Channel`, `Type`, `Subject?`, `Body`, `Recipient`, `RelatedEntityType?`, `RelatedEntityId?`, `ScheduledFor?`
- **Action:** Creates Notification entity with Status = Queued
- **Returns:** `Result<Guid>` (notification ID)
- **Usage:** Called internally by payment handlers, background jobs — not by controllers directly

#### ProcessNotificationQueueCommand (Background Job)

- **Input:** `BatchSize` (default 50)
- **Action:**
  1. Fetches Queued notifications (or Failed with RetryCount < MaxRetries) where ScheduledFor <= now
  2. For each: calls `INotificationSender.SendAsync()` (email or SMS)
  3. Updates status: Sent or Failed with reason
- **Returns:** `Result<int>` (count processed)

### 5.6 Payment Mapping Helpers

Create `PaymentMappings.cs` in `Application/Payments/` following the Phase 2 pattern of `LendingMappings.cs`:

```
static PaymentSummaryDto ToSummaryDto(this Payment payment)
static PaymentDetailDto ToDetailDto(this Payment payment, IEnumerable<PaymentStatusHistory> history)
static DisbursementTransferDto ToDto(this DisbursementTransfer transfer)
static AutoDebitMandateDto ToDto(this AutoDebitMandate mandate)
static PaymentReceiptDto ToReceiptDto(this Payment payment, Loan loan, Emi emi)
```

Create `AnalyticsMappings.cs` in `Application/Analytics/`:

```
static TransactionLogSummaryDto ToSummaryDto(this TransactionLog log)
static TransactionRecordDto ToDto(this TransactionRecord record)
static FinancialStatementDto ToDto(this FinancialStatement statement)
```

---

## 6. Application Layer — Validators

Every command must have a corresponding `AbstractValidator<TCommand>`. Validators are auto-discovered by the existing `ValidationBehavior` pipeline.

### Key Validation Rules

| Command | Rule | Error Message |
|---|---|---|
| `CreatePaymentOrderCommand` | Amount > 0 | "Payment amount must be greater than zero" |
| `CreatePaymentOrderCommand` | LoanId not empty | "Loan ID is required" |
| `CreatePaymentOrderCommand` | EmiId not empty | "EMI ID is required" |
| `VerifyPaymentCommand` | RazorpayOrderId not empty | "Razorpay order ID is required" |
| `VerifyPaymentCommand` | RazorpayPaymentId not empty | "Razorpay payment ID is required" |
| `VerifyPaymentCommand` | RazorpaySignature not empty | "Razorpay signature is required" |
| `ProcessWebhookCommand` | RawBody not empty | "Webhook body is required" |
| `ProcessWebhookCommand` | SignatureHeader not empty | "Signature header is required" |
| `InitiateDisbursementCommand` | BeneficiaryIfsc matches `^[A-Z]{4}0[A-Z0-9]{6}$` | "Invalid IFSC code format" |
| `InitiateDisbursementCommand` | BeneficiaryAccountNumber length 9-18 digits | "Invalid bank account number" |
| `InitiateDisbursementCommand` | BeneficiaryName not empty, max 200 chars | "Beneficiary name is required" |
| `SetupAutoDebitCommand` | LoanId not empty | "Loan ID is required" |
| `InitiateRefundCommand` | Amount > 0 if provided | "Refund amount must be positive" |
| `InitiateRefundCommand` | Reason not empty, max 500 chars | "Refund reason is required" |
| `UploadTransactionLogCommand` | File not null | "File is required" |
| `UploadTransactionLogCommand` | File size ≤ 10 MB | "File size must not exceed 10 MB" |
| `UploadTransactionLogCommand` | File extension in {.csv, .xlsx, .xls, .pdf} | "Unsupported file format. Allowed: CSV, XLSX, XLS, PDF" |
| `OverrideCategoryCommand` | NewCategory not empty, max 50 chars | "Category is required" |
| `OverrideCategoryCommand` | NewCategory in known categories list | "Unknown category: '{value}'" |

### Recommendation: Custom FluentValidation Extensions

```
RuleFor(x => x.IfscCode).ValidIndianIfsc()
    → Regex: ^[A-Z]{4}0[A-Z0-9]{6}$
    → Message: "IFSC code must be 11 characters: 4 letters + 0 + 6 alphanumeric"

RuleFor(x => x.AccountNumber).ValidBankAccountNumber()
    → 9-18 digits only
    → Message: "Bank account number must be 9-18 digits"
```

Register these as FluentValidation extension methods in `Application/Common/Validators/IndianBankValidators.cs`.

---

## 7. Application Layer — Pipeline Behaviours

### 7.1 TransactionBehavior (New — if not already in Phase 2)

**Purpose:** Wraps command handlers in a DB transaction. Critical for payment commands that update multiple entities atomically.

**File:** `Application/Common/Behaviors/TransactionBehavior.cs`

**Design:**
- Apply to commands marked with `ITransactionalCommand` interface
- Uses `IUnitOfWork.BeginTransactionAsync()` / `CommitTransactionAsync()` / `RollbackTransactionAsync()`
- On exception: rollback and rethrow
- Log transaction begin/commit/rollback events

**Commands requiring transactions (Phase 3):**
- `CreatePaymentOrderCommand` — creates Payment + calls Razorpay
- `ProcessWebhookCommand` — updates Payment + EMI + Loan + Notification in one unit
- `InitiateDisbursementCommand` — creates DisbursementTransfer + potentially updates Loan
- `CompleteForeclosurePaymentCommand` — updates Payment + Loan + EMIs + Mandate
- `UploadTransactionLogCommand` — creates TransactionLog + N TransactionRecords + FinancialStatement
- `InitiateRefundCommand` — updates Payment + reverses EMI + updates Loan

### 7.2 IdempotencyBehavior (New — Phase 3)

**Purpose:** Prevents duplicate command execution for payment-related operations. Uses the Payment `Receipt` field as the idempotency key.

**File:** `Application/Common/Behaviors/IdempotencyBehavior.cs`

**Design:**
- Apply to commands marked with `IIdempotentCommand` interface
- The interface requires a `string IdempotencyKey` property
- Before handler execution: check if a Payment with this Receipt already exists and is Captured
  - If yes: return the existing result (skip handler entirely)
  - If no: proceed to handler
- After handler execution: the Receipt uniqueness constraint in DB provides the final safety net

**Recommendation:** This behavior should be registered AFTER `ValidationBehavior` but BEFORE `TransactionBehavior` in the MediatR pipeline:

```
ValidationBehavior → IdempotencyBehavior → TransactionBehavior → Handler
```

### 7.3 Updated Pipeline Registration

Update `Program.cs` for both Api and AdminApi:

```csharp
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(AssemblyReference).Assembly);
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));      // 1st: validate inputs
    cfg.AddOpenBehavior(typeof(IdempotencyBehavior<,>));      // 2nd: check duplicates
    cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));      // 3rd: wrap in transaction
    cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));      // 4th: measure execution time
});
```

---

## 8. Infrastructure — Repository Interfaces & Implementations

### 8.1 New Repository Interfaces

Add to `Application/Abstractions/Repositories/Payments/`:

| Interface | Key Methods |
|---|---|
| `IPaymentRepository` | `GetByIdAsync(id)`, `GetByIdWithHistoryAsync(id)`, `GetByRazorpayOrderIdAsync(orderId)`, `GetByRazorpayPaymentIdAsync(paymentId)`, `GetByReceiptAsync(receipt)`, `GetByBorrowerIdAsync(borrowerId, loanId?, status?, page, size)`, `GetByLoanIdAsync(loanId, page, size)`, `AddAsync(payment)`, `UpdateAsync(payment, rowVersion)`, `GetNextPaymentNumberSequenceAsync()`, `GetStalePaymentsAsync(olderThan)` |
| `IPaymentStatusHistoryRepository` | `GetByPaymentIdAsync(paymentId)`, `AddAsync(entry)` |
| `IDisbursementTransferRepository` | `GetByLoanIdAsync(loanId)`, `GetByIdAsync(id)`, `GetPendingTransfersAsync()`, `AddAsync(transfer)`, `UpdateAsync(transfer, rowVersion)` |
| `IAutoDebitMandateRepository` | `GetByLoanIdAsync(loanId)`, `GetActiveMandateByLoanIdAsync(loanId)`, `GetByIdAsync(id)`, `AddAsync(mandate)`, `UpdateAsync(mandate, rowVersion)` |

Add to `Application/Abstractions/Repositories/Analytics/`:

| Interface | Key Methods |
|---|---|
| `ITransactionLogRepository` | `GetByIdAsync(id)`, `GetByIdWithRecordsAsync(id)`, `GetByUserIdAsync(userId, page, size)`, `AddAsync(log)`, `UpdateAsync(log, rowVersion)` |
| `ITransactionRecordRepository` | `GetByLogIdAsync(logId, category?, dateFrom?, dateTo?, type?, page, size)`, `GetByIdAsync(id)`, `AddRangeAsync(records)`, `UpdateAsync(record, rowVersion)` |
| `IFinancialStatementRepository` | `GetByTransactionLogIdAsync(logId)`, `GetByBorrowerIdAsync(borrowerId)`, `AddAsync(statement)`, `UpdateAsync(statement, rowVersion)` |

Add to `Application/Abstractions/Repositories/`:

| Interface | Key Methods |
|---|---|
| `INotificationRepository` | `GetQueuedAsync(batchSize, scheduledBefore)`, `GetByUserIdAsync(userId, page, size)`, `AddAsync(notification)`, `UpdateAsync(notification, rowVersion)` |

### 8.2 Update IUnitOfWork

Add new repository properties:

```csharp
// Phase 3: Payments
IPaymentRepository Payments { get; }
IPaymentStatusHistoryRepository PaymentStatusHistory { get; }
IDisbursementTransferRepository DisbursementTransfers { get; }
IAutoDebitMandateRepository AutoDebitMandates { get; }

// Phase 3: Analytics
ITransactionLogRepository TransactionLogs { get; }
ITransactionRecordRepository TransactionRecords { get; }
IFinancialStatementRepository FinancialStatements { get; }

// Phase 3: Notifications
INotificationRepository Notifications { get; }
```

### 8.3 Update UnitOfWork Implementation

Add lazy-initialised fields in `UnitOfWork.cs` following the existing pattern:

```csharp
private IPaymentRepository? _paymentRepository;
public IPaymentRepository Payments => _paymentRepository ??= new PaymentRepository(_context);

private IDisbursementTransferRepository? _disbursementTransferRepository;
public IDisbursementTransferRepository DisbursementTransfers
    => _disbursementTransferRepository ??= new DisbursementTransferRepository(_context);

// ... repeat for all new repositories
```

### 8.4 Repository Implementation Notes

All new repositories follow the `BaseRepository<TEntity>` pattern:

- **Read queries:** Use `AsNoTracking()` for all SELECT operations
- **Concurrency:** Use `SetOriginalRowVersion()` for updates (from `BaseRepository`)
- **Pagination:** Return `(IEnumerable<T> Items, int TotalCount)` tuples
- **Special queries:**
  - `PaymentRepository.GetStalePaymentsAsync(TimeSpan olderThan)` — for abandoned payment cleanup job
  - `PaymentRepository.GetByRazorpayOrderIdAsync()` — must be efficient (indexed lookup for webhook processing)
  - `TransactionRecordRepository.AddRangeAsync()` — bulk insert for parsed transactions

### 8.5 Database Sequence for Payment Numbers

Add via migration:

```sql
CREATE SEQUENCE dbo.PaymentNumberSeq
    AS INT
    START WITH 1
    INCREMENT BY 1
    NO CACHE;
```

Used by `PaymentRepository.GetNextPaymentNumberSequenceAsync()`.

---

## 9. Infrastructure — EF Core Configuration & Migrations

### 9.1 Entity Configurations

Create `IEntityTypeConfiguration<T>` for each new entity in `Infrastructure/Persistence/Configurations/`:

#### PaymentConfiguration (`Configurations/Payments/PaymentConfiguration.cs`)

| Rule | Detail |
|---|---|
| Table name | `"Payments"` |
| Unique index | `IX_Payment_PaymentNumber` on `PaymentNumber` |
| Filtered unique index | `IX_Payment_RazorpayOrderId` on `RazorpayOrderId` WHERE `RazorpayOrderId IS NOT NULL` |
| Filtered unique index | `IX_Payment_RazorpayPaymentId` on `RazorpayPaymentId` WHERE `RazorpayPaymentId IS NOT NULL` |
| Unique index | `IX_Payment_Receipt` on `Receipt` |
| Index | `IX_Payment_BorrowerId_Status` on `(BorrowerId, Status)` — for payment history queries |
| Index | `IX_Payment_LoanId` on `LoanId` — for loan-specific payment lookup |
| Index | `IX_Payment_EmiId` on `EmiId` — for EMI-specific payment lookup |
| Index | `IX_Payment_Status_InitiatedAt` on `(Status, InitiatedAt)` — for stale payment cleanup |
| FK | `LoanId` → `Loan.Id` (Restrict) |
| FK | `EmiId` → `Emi.Id` (Restrict, nullable) |
| FK | `BorrowerId` → `Borrower.Id` (Restrict) |
| Precision | `Amount`, `RefundAmount` → `decimal(18,2)` |
| Precision | `GatewayFee`, `GatewayTax` → `decimal(18,4)` |
| Enum conversion | `Status`, `PaymentType`, `ReconciliationStatus` → stored as int |
| Navigation | `Payment` → `ICollection<PaymentStatusHistory>` |

#### PaymentStatusHistoryConfiguration

| Rule | Detail |
|---|---|
| Table name | `"PaymentStatusHistory"` |
| Base class | `AuditLogEntity` — **NO soft-delete filter** |
| FK | `PaymentId` → `Payment.Id` (Cascade) |
| Index | `IX_PaymentStatusHistory_PaymentId` on `PaymentId` |
| No RowVersion | Append-only — no concurrency control needed |

#### DisbursementTransferConfiguration

| Rule | Detail |
|---|---|
| Table name | `"DisbursementTransfers"` |
| Unique index | `IX_DisbursementTransfer_LoanId` on `LoanId` (one per loan) |
| FK | `LoanId` → `Loan.Id` (Restrict) |
| FK | `BorrowerId` → `Borrower.Id` (Restrict) |
| Precision | `Amount` → `decimal(18,2)` |

#### AutoDebitMandateConfiguration

| Rule | Detail |
|---|---|
| Table name | `"AutoDebitMandates"` |
| Index | `IX_AutoDebitMandate_LoanId_Status` on `(LoanId, Status)` |
| FK | `LoanId` → `Loan.Id` (Restrict) |
| FK | `BorrowerId` → `Borrower.Id` (Restrict) |
| Precision | `MaxAmount` → `decimal(18,2)` |

#### TransactionLogConfiguration

| Rule | Detail |
|---|---|
| Table name | `"TransactionLogs"` |
| Index | `IX_TransactionLog_UserId` on `UserId` |
| Index | `IX_TransactionLog_BorrowerId` on `BorrowerId` (nullable FK) |
| Enum conversion | `FileFormat`, `ParseStatus` → stored as int |

#### TransactionRecordConfiguration

| Rule | Detail |
|---|---|
| Table name | `"TransactionRecords"` |
| Index | `IX_TransactionRecord_TransactionLogId` on `TransactionLogId` |
| Index | `IX_TransactionRecord_Category` on `(TransactionLogId, Category)` — for category filter |
| Index | `IX_TransactionRecord_TransactionDate` on `(TransactionLogId, TransactionDate)` — for date range filter |
| FK | `TransactionLogId` → `TransactionLog.Id` (Cascade) |
| Precision | `Amount`, `RunningBalance` → `decimal(18,2)` |
| Precision | `CategoryConfidence` → `decimal(3,2)` |

#### FinancialStatementConfiguration

| Rule | Detail |
|---|---|
| Table name | `"FinancialStatements"` |
| Unique index | `IX_FinancialStatement_TransactionLogId` on `TransactionLogId` |
| FK | `TransactionLogId` → `TransactionLog.Id` (Cascade) |
| Precision | All money columns → `decimal(18,2)` |
| Precision | `SavingsRate`, `IncomeStabilityScore` → `decimal(5,2)` |
| JSON columns | `IncomeBreakdown`, `ExpenseBreakdown`, `MonthlyTrends`, `TopExpenseCategories` → `nvarchar(max)` |

#### NotificationConfiguration

| Rule | Detail |
|---|---|
| Table name | `"Notifications"` |
| Index | `IX_Notification_UserId_Status` on `(UserId, Status)` |
| Index | `IX_Notification_Status_ScheduledFor` on `(Status, ScheduledFor)` — for queue processing |
| Enum conversion | `Channel`, `Type`, `Status` → stored as int |

### 9.2 DbContext Updates

Add to `ApplicationDbContext`:

```csharp
// Phase 3: Payments
public DbSet<Payment> Payments { get; set; } = null!;
public DbSet<PaymentStatusHistory> PaymentStatusHistory { get; set; } = null!;
public DbSet<DisbursementTransfer> DisbursementTransfers { get; set; } = null!;
public DbSet<AutoDebitMandate> AutoDebitMandates { get; set; } = null!;

// Phase 3: Analytics
public DbSet<TransactionLog> TransactionLogs { get; set; } = null!;
public DbSet<TransactionRecord> TransactionRecords { get; set; } = null!;
public DbSet<FinancialStatement> FinancialStatements { get; set; } = null!;

// Phase 3: Notifications
public DbSet<Notification> Notifications { get; set; } = null!;
```

### 9.3 Migrations

Create these migrations in order:

1. **`AddPaymentEntities`** — Payment, PaymentStatusHistory, DisbursementTransfer, AutoDebitMandate tables + PaymentNumberSeq sequence
2. **`AddAnalyticsEntities`** — TransactionLog, TransactionRecord, FinancialStatement tables
3. **`AddNotificationEntity`** — Notification table
4. **`AddBorrowerBankFields`** — Add `BankAccountNumber`, `BankAccountIfsc`, `BankName` to `Borrower` entity (needed for disbursement — see Recommendations)

### 9.4 Soft-Delete Exceptions

`PaymentStatusHistory` extends `AuditLogEntity` (following the same pattern as Phase 2's `LoanStatusHistory` and `ApplicationStatusHistory`). This means:
- No `IsDeleted` column
- No global query filter for soft-delete
- Append-only: no UPDATE or DELETE operations

---

## 10. Infrastructure — Razorpay Integration Service

### 10.1 Service Interface

**File:** `Application/Abstractions/IRazorpayService.cs`

```csharp
public interface IRazorpayService
{
    /// <summary>Creates a Razorpay order for EMI or foreclosure payment.</summary>
    Task<RazorpayOrderResult> CreateOrderAsync(
        decimal amountInRupees,
        string receipt,
        string currency = "INR",
        Dictionary<string, string>? notes = null,
        CancellationToken ct = default);

    /// <summary>Verifies Razorpay client-side payment signature.</summary>
    bool VerifyPaymentSignature(string orderId, string paymentId, string signature);

    /// <summary>Verifies Razorpay webhook signature.</summary>
    bool VerifyWebhookSignature(string rawBody, string signatureHeader);

    /// <summary>Fetches payment details from Razorpay for enrichment.</summary>
    Task<RazorpayPaymentDetail> GetPaymentDetailAsync(
        string razorpayPaymentId,
        CancellationToken ct = default);

    /// <summary>Creates a transfer (disbursement) via Razorpay Routes API.</summary>
    Task<RazorpayTransferResult> CreateTransferAsync(
        string accountNumber,
        string ifscCode,
        string beneficiaryName,
        decimal amountInRupees,
        string referenceId,
        CancellationToken ct = default);

    /// <summary>Fetches transfer status (for UTR polling).</summary>
    Task<RazorpayTransferDetail> GetTransferDetailAsync(
        string transferId,
        CancellationToken ct = default);

    /// <summary>Creates a subscription for auto-debit (e-mandate).</summary>
    Task<RazorpaySubscriptionResult> CreateSubscriptionAsync(
        string customerId,
        decimal maxAmountInRupees,
        int totalCount,
        CancellationToken ct = default);

    /// <summary>Creates or fetches a Razorpay customer.</summary>
    Task<string> GetOrCreateCustomerAsync(
        string name,
        string email,
        string phone,
        CancellationToken ct = default);

    /// <summary>Cancels a Razorpay subscription.</summary>
    Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct = default);

    /// <summary>Creates a refund for a captured payment.</summary>
    Task<RazorpayRefundResult> CreateRefundAsync(
        string razorpayPaymentId,
        decimal? amountInRupees,
        string reason,
        CancellationToken ct = default);
}
```

### 10.2 Result Types

```
RazorpayOrderResult { OrderId, Amount (paise), Currency, Receipt, Status }
RazorpayPaymentDetail { PaymentId, Method, Bank, Vpa, CardNetwork, Fee, Tax, CapturedAt }
RazorpayTransferResult { TransferId, Status, Amount }
RazorpayTransferDetail { TransferId, Status, UtrNumber, CompletedAt, FailureReason }
RazorpaySubscriptionResult { SubscriptionId, CustomerId, Status, ShortUrl }
RazorpayRefundResult { RefundId, Amount, Status }
```

Place these in `Application/Abstractions/Models/` as simple records.

### 10.3 Service Implementation

**File:** `Infrastructure/Services/RazorpayService.cs`

**Key Implementation Details:**

1. **HTTP Client:** Use `IHttpClientFactory` with a named client `"Razorpay"`. Configure base address `https://api.razorpay.com/v1/` with basic auth (KeyId:KeySecret).

2. **Amount Conversion:** Razorpay uses **paise** (₹1 = 100 paise). All methods accept rupees and convert internally:
   ```csharp
   var roundedAmountInRupees = MoneyConstants.Round(amountInRupees);
   int amountInPaise = checked((int)(roundedAmountInRupees * 100m));
   ```
   Round first using `MoneyConstants.Round` (AwayFromZero), then convert to `int` because Razorpay does not accept fractional paise. Use a `checked` conversion so overflow is not silently ignored.

3. **Signature Verification:**
   ```csharp
   public bool VerifyPaymentSignature(string orderId, string paymentId, string signature)
   {
       var data = $"{orderId}|{paymentId}";
       var expectedSignature = ComputeHmacSha256(data, _options.KeySecret);
       return CryptographicOperations.FixedTimeEquals(
           Encoding.UTF8.GetBytes(expectedSignature),
           Encoding.UTF8.GetBytes(signature));
   }

   public bool VerifyWebhookSignature(string rawBody, string signatureHeader)
   {
       var expectedSignature = ComputeHmacSha256(rawBody, _options.WebhookSecret);
       return CryptographicOperations.FixedTimeEquals(
           Encoding.UTF8.GetBytes(expectedSignature),
           Encoding.UTF8.GetBytes(signatureHeader));
   }

   private static string ComputeHmacSha256(string data, string secret)
   {
       using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
       var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
       return Convert.ToHexString(hash).ToLowerInvariant();
   }
   ```

4. **Error Handling:** Razorpay API returns errors as:
   ```json
   { "error": { "code": "BAD_REQUEST_ERROR", "description": "...", "field": "..." } }
   ```
   Parse these into a `RazorpayApiException` with Code, Description, Field properties. Let this bubble up to the command handler, which wraps it in `Result.Failure()`.

5. **Resilience:** Register the named `HttpClient` with Polly policies via Aspire ServiceDefaults:
   - Retry: 2 retries with exponential backoff (1s, 2s) for 5xx and timeout errors
   - Timeout: 10 seconds per request (Razorpay API SLA is <3s)
   - Circuit breaker: Break after 5 consecutive failures, half-open after 30s

### 10.4 Configuration

```json
{
  "Razorpay": {
    "KeyId": "rzp_test_...",
    "KeySecret": "...",
    "WebhookSecret": "...",
    "BaseUrl": "https://api.razorpay.com/v1/"
  }
}
```

**Options class:** `Infrastructure/Options/RazorpayOptions.cs`

```csharp
public class RazorpayOptions
{
    public const string SectionName = "Razorpay";
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.razorpay.com/v1/";
}
```

**DI Registration:**

```csharp
services.Configure<RazorpayOptions>(configuration.GetSection(RazorpayOptions.SectionName));
services.AddHttpClient("Razorpay", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<RazorpayOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.KeyId}:{options.KeySecret}"));
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
});
services.AddScoped<IRazorpayService, RazorpayService>();
```

### 10.5 Testing the Razorpay Service

- **Unit Tests:** Mock `IHttpClientFactory` to return canned Razorpay JSON responses. Test order creation, signature verification, error parsing.
- **Integration Tests:** Use Razorpay Test Mode (`rzp_test_*` keys). Create real orders, verify signatures with test credentials.
- **Signature Test Vectors:** Razorpay provides known test payment IDs and signatures in their documentation. Use these for deterministic unit tests.

---

## 11. Infrastructure — Bank Statement Parsers

### 11.1 Parser Interface & Resolver

**File:** `Application/Abstractions/ITransactionParser.cs`

```csharp
public interface ITransactionParser
{
    bool CanParse(string contentType, string fileExtension);
    Task<ParseResult> ParseAsync(Stream fileStream, CancellationToken ct);
}

public record ParseResult(
    IReadOnlyList<RawTransactionRow> Rows,
    IReadOnlyList<ParseError> Errors,
    string? DetectedBankName,
    string? DetectedAccountLast4);

public record RawTransactionRow(
    DateOnly TransactionDate,
    string Description,
    decimal Amount,
    TransactionType Type,
    decimal? RunningBalance,
    int RowNumber);

public record ParseError(int RowNumber, string Column, string Message);
```

**File:** `Application/Analytics/TransactionParserResolver.cs`

```csharp
public class TransactionParserResolver
{
    private readonly IEnumerable<ITransactionParser> _parsers;

    public TransactionParserResolver(IEnumerable<ITransactionParser> parsers)
        => _parsers = parsers;

    public ITransactionParser Resolve(string contentType, string extension)
        => _parsers.FirstOrDefault(p => p.CanParse(contentType, extension))
           ?? throw new UnsupportedFileFormatException(extension);
}
```

### 11.2 CSV Parser

**File:** `Infrastructure/Parsers/CsvTransactionParser.cs`

**Library:** CsvHelper (already in `Directory.Packages.props`)

**Implementation Details:**

1. **Header Detection:** Read first row. Look for common column names:
   - Date columns: "Date", "Transaction Date", "Txn Date", "Value Date"
   - Description columns: "Description", "Narration", "Particulars", "Details"
   - Debit columns: "Debit", "Withdrawal", "Dr"
   - Credit columns: "Credit", "Deposit", "Cr"
   - Balance columns: "Balance", "Running Balance", "Closing Balance"

2. **Date Format Handling:** Try multiple formats in order:
   - `dd/MM/yyyy`, `dd-MM-yyyy`, `MM/dd/yyyy`, `yyyy-MM-dd`, `dd MMM yyyy`
   - If none match → record in ParseErrors, skip row

3. **Amount Handling:**
   - If separate Debit/Credit columns: use column position to determine type
   - If single Amount column with +/- prefix: parse sign
   - Remove currency symbols (₹, Rs, INR), commas, spaces before parsing
   - Use `decimal.TryParse` with `InvariantCulture`

4. **Bank-Specific Format Detection:**
   - HDFC: Header contains "HDFC BANK" → use HDFC column mapping
   - SBI: Header contains "State Bank" → use SBI column mapping
   - ICICI: Header contains "ICICI Bank" → use ICICI column mapping
   - Generic: Fall back to auto-detection by column names

5. **Corner Cases:**
   - BOM (Byte Order Mark) at start of file → CsvHelper handles this
   - Empty rows → skip
   - Summary/footer rows (e.g., "Total", "Balance Carried Forward") → skip if amount parse fails
   - Encoding: Try UTF-8 first, fall back to Windows-1252 (common for Indian bank exports)

### 11.3 Excel Parser

**File:** `Infrastructure/Parsers/ExcelTransactionParser.cs`

**Library:** ClosedXML (MIT — recommended over EPPlus for licensing reasons) or EPPlus

**Implementation Details:**

1. **Worksheet Selection:** Use first worksheet. If multiple worksheets, check for one named "Statement" or "Transactions".
2. **Header Row Detection:** Scan first 10 rows looking for a row containing "Date" and "Description" (or synonyms). The row after is data start.
3. **Column Mapping:** Same logic as CSV parser — map by column header names.
4. **Cell Type Handling:** Excel cells may be typed (DateTime, Number, Text). Handle all types.
5. **Corner Cases:**
   - Merged cells → skip merged ranges
   - Hidden rows → include (they may contain valid data)
   - Password-protected files → return ParseStatus = Failed with "File is password protected"

### 11.4 PDF Parser

**File:** `Infrastructure/Parsers/PdfTransactionParser.cs`

**Library:** PdfPig (Apache 2.0)

**Implementation Details:**

1. **Text Extraction:** Use `PdfDocument.GetPage(i).GetWords()` to extract words with positions.
2. **Table Detection:**
   - Group words by Y-coordinate (same line = same row)
   - Group columns by X-coordinate ranges
   - Identify table boundaries by looking for header row (Date, Description, Debit, Credit, Balance)
3. **Row Parsing:** For each detected row, extract date, description, amounts.
4. **Corner Cases:**
   - Scanned/image PDFs → PdfPig extracts NO text. Return ParseStatus = Failed with "PDF appears to be scanned. Please upload a digital/text PDF."
   - Multi-page tables → continue table detection across pages
   - Headers repeated on each page → detect and skip
   - Very complex layouts → may fail. Log errors, return PartiallyParsed.

**Recommendation:** PDF parsing is the most fragile. Start with support for 3-4 major Indian bank PDF formats (HDFC, SBI, ICICI, Axis). Add bank-specific template detection if generic parsing fails.

### 11.5 Categorisation Engine

**File:** `Application/Analytics/TransactionCategorizationEngine.cs`

Registered as **singleton** in DI. See Domain section (01-DOMAIN_AND_OVERVIEW.md, §4.6) for the full categorisation rules table.

**Implementation:**

```csharp
public class TransactionCategorizationEngine
{
    private static readonly IReadOnlyList<CategoryRule> Rules = new[]
    {
        new CategoryRule("Salary Income", new[] { "salary", "payroll", "ctc", "stipend", "wages" }, true),
        new CategoryRule("Freelance", new[] { "freelance", "consulting", "invoice", "professional fee" }, true),
        new CategoryRule("Interest Income", new[] { "interest credit", "int.cr", "interest on fd", "savings interest" }, true),
        new CategoryRule("Refund", new[] { "refund", "reversal", "cashback" }, true),
        new CategoryRule("EMI / Loan", new[] { "emi", "loan repay", "instalment", "home loan", "car loan" }, false),
        new CategoryRule("Rent", new[] { "rent", "housing", "pg", "hostel", "landlord" }, false),
        new CategoryRule("Groceries", new[] { "swiggy", "zomato", "bigbasket", "blinkit", "grocer", "dmart", "more" }, false),
        new CategoryRule("Utilities", new[] { "electricity", "water", "broadband", "gas", "mobile recharge", "jio", "airtel" }, false),
        new CategoryRule("Insurance", new[] { "insurance", "lic", "premium", "health insurance", "term plan" }, false),
        new CategoryRule("Fuel", new[] { "petrol", "diesel", "fuel", "hp", "bpcl", "iocl" }, false),
        new CategoryRule("Education", new[] { "school", "college", "university", "tuition", "coursera", "udemy" }, false),
        new CategoryRule("Medical", new[] { "hospital", "pharmacy", "medical", "apollo", "doctor", "diagnostic" }, false),
        new CategoryRule("Shopping", new[] { "amazon", "flipkart", "myntra", "shopping", "retail" }, false),
        new CategoryRule("Entertainment", new[] { "netflix", "hotstar", "spotify", "movie", "pvr", "inox" }, false),
        new CategoryRule("ATM / Cash", new[] { "atm", "cash withdrawal", "cash deposit" }, false),
        new CategoryRule("Transfer", new[] { "neft", "imps", "rtgs", "upi", "transfer", "google pay", "phonepe", "paytm" }, false),
    };

    public CategorisationResult Categorise(string description)
    {
        var lower = description.ToLowerInvariant();
        foreach (var rule in Rules)
        {
            var matchedKeyword = rule.Keywords.FirstOrDefault(k => lower.Contains(k));
            if (matchedKeyword != null)
            {
                return new CategorisationResult(
                    Category: rule.Name,
                    SubCategory: matchedKeyword.Length > 3 ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(matchedKeyword) : null,
                    Confidence: 1.0m,
                    IsIncome: rule.IsIncome);
            }
        }
        return new CategorisationResult("Other", null, 0.5m, false);
    }
}

public record CategoryRule(string Name, string[] Keywords, bool IsIncome);
public record CategorisationResult(string Category, string? SubCategory, decimal Confidence, bool IsIncome);
```

### 11.6 Recurrence Detection

**File:** `Application/Analytics/RecurrenceDetector.cs`

**Algorithm:**
1. Group transactions by normalised description (lowered, trimmed, numbers removed)
2. For each group with ≥ 2 transactions:
   - Sort by date
   - Calculate intervals between consecutive transactions
   - If all intervals are 28-32 days → "Monthly"
   - If all intervals are 6-8 days → "Weekly"
   - If all intervals are 13-16 days → "Bi-Weekly"
3. Mark matching TransactionRecords as `IsRecurring = true` with `RecurrencePattern`

**Corner Cases:**
- Salary on different dates each month (25th, 28th, 1st) → still Monthly if intervals are consistent
- One-off duplicate (e.g., two Swiggy orders same day) → NOT recurring (need ≥ 3 for Monthly pattern)

### 11.7 DI Registration for Parsers

```csharp
// In DependencyInjection.cs
services.AddScoped<ITransactionParser, CsvTransactionParser>();
services.AddScoped<ITransactionParser, ExcelTransactionParser>();
services.AddScoped<ITransactionParser, PdfTransactionParser>();
services.AddScoped<TransactionParserResolver>();
services.AddSingleton<TransactionCategorizationEngine>();
services.AddScoped<RecurrenceDetector>();
```

---

## 12. Infrastructure — Notification Service

### 12.1 Service Interface

**File:** `Application/Abstractions/INotificationSender.cs`

```csharp
public interface INotificationSender
{
    Task<NotificationSendResult> SendAsync(Notification notification, CancellationToken ct);
}

public record NotificationSendResult(bool Success, string? ExternalId, string? ErrorMessage);
```

### 12.2 Email Implementation (SendGrid)

**File:** `Infrastructure/Services/SendGridNotificationSender.cs`

**Library:** SendGrid NuGet package

**Implementation Details:**

1. **HTML Email Templates:** Use Razor-based email templates stored as embedded resources or `.cshtml` files. Templates for:
   - `PaymentConfirmation.cshtml` — Payment amount, loan number, EMI number, payment method, date
   - `PaymentFailed.cshtml` — Failed payment details, retry link
   - `EmiReminder.cshtml` — EMI due in 3 days, amount, "Pay Now" button link
   - `OverdueAlert.cshtml` — EMI overdue, late fee accruing, "Pay Now" button link
   - `DisbursementConfirmation.cshtml` — Loan disbursed, amount, UTR, bank details
   - `LoanClosed.cshtml` — Loan fully paid, congratulations
   - `AutoDebitSetup.cshtml` — Mandate activated, next debit date
   - `AutoDebitFailed.cshtml` — Auto-debit failed, pay manually

2. **Template Rendering:** Use a simple `IEmailTemplateRenderer` service that takes template name + model dictionary → HTML string. Consider using `RazorLight` NuGet package for Razor template rendering outside of ASP.NET.

3. **SendGrid API:**
   ```csharp
   var client = new SendGridClient(_options.ApiKey);
   var msg = new SendGridMessage
   {
       From = new EmailAddress(_options.FromEmail, _options.FromName),
       Subject = notification.Subject,
       HtmlContent = notification.Body,
   };
   msg.AddTo(notification.Recipient);
   var response = await client.SendEmailAsync(msg, ct);
   ```

4. **Error Handling:**
   - 2xx → Sent successfully, capture `X-Message-Id` as ExternalId
   - 4xx → Bad request (invalid email, etc.) → mark as Failed permanently (no retry)
   - 5xx → Server error → mark as Failed, will be retried
   - Network timeout → mark as Failed, will be retried

### 12.3 Configuration

```json
{
  "Notifications": {
    "SendGrid": {
      "ApiKey": "SG.xxx...",
      "FromEmail": "noreply@velocitycredit.in",
      "FromName": "Velocity Credit"
    },
    "Sms": {
      "Provider": "Twilio",
      "AccountSid": "...",
      "AuthToken": "...",
      "FromNumber": "+91..."
    }
  }
}
```

### 12.4 Notification Templates — Content

| Type | Subject | Key Content |
|---|---|---|
| PaymentConfirmation | "Payment of ₹{amount} received — Loan {loanNumber}" | Amount, date, payment method, EMI number, remaining EMIs |
| PaymentFailed | "Payment failed — Loan {loanNumber}" | Error reason, "Try Again" link |
| EmiReminder | "EMI of ₹{amount} due on {date}" | Amount, due date, loan number, "Pay Now" button |
| OverdueAlert | "⚠️ EMI overdue — Loan {loanNumber}" | Overdue amount, late fee accruing, days overdue, "Pay Now" button |
| DisbursementConfirmation | "Loan ₹{amount} disbursed to your account" | Amount, UTR, bank account (masked), expected credit date |
| LoanClosed | "🎉 Loan {loanNumber} fully paid!" | Congratulations, loan summary, total paid |
| AutoDebitSetup | "Auto-debit set up for Loan {loanNumber}" | Next debit date, amount, bank account (masked) |
| AutoDebitFailed | "Auto-debit failed — Loan {loanNumber}" | Failure reason, "Pay Manually" link |

### 12.5 Development Mode: Log-Only Sender

For development/testing, register a `LoggingNotificationSender` that logs the notification instead of sending it:

```csharp
public class LoggingNotificationSender : INotificationSender
{
    private readonly ILogger<LoggingNotificationSender> _logger;

    public Task<NotificationSendResult> SendAsync(Notification notification, CancellationToken ct)
    {
        _logger.LogInformation(
            "📧 [DEV] Would send {Channel} to {Recipient}: {Subject}",
            notification.Channel, notification.Recipient, notification.Subject);
        return Task.FromResult(new NotificationSendResult(true, $"dev-{Guid.NewGuid():N}", null));
    }
}
```

Toggle via configuration:
```csharp
if (environment.IsDevelopment())
    services.AddScoped<INotificationSender, LoggingNotificationSender>();
else
    services.AddScoped<INotificationSender, SendGridNotificationSender>();
```

---

## 13. Infrastructure — Background Jobs

### 13.1 Hosted Service Pattern

Use `IHostedService` with `PeriodicTimer` for scheduled background jobs. Register in `Program.cs`:

```csharp
builder.Services.AddHostedService<EmiStatusUpdateJob>();
builder.Services.AddHostedService<StalePaymentCleanupJob>();
builder.Services.AddHostedService<NotificationProcessorJob>();
builder.Services.AddHostedService<DisbursementPollingJob>();
```

### 13.2 EMI Status Update Job

**File:** `Infrastructure/Jobs/EmiStatusUpdateJob.cs`

**Schedule:** Runs daily at 00:30 UTC (06:00 IST)

**Actions:**
1. **Upcoming → Due:** Find all EMIs with `DueDate == today` and `Status == Upcoming`. Bulk update to `Due`.
2. **Due → Overdue:** Find all EMIs with `DueDate < today` and `Status == Due`. Bulk update to `Overdue`.
3. **Late Fee Recalculation:** For all Overdue EMIs, recalculate `LateFee` using `Emi.CalculateLateFee()`. Update `LateFeeCalculatedAt`.
4. **NPA Detection:** For loans with any EMI overdue > 90 days, call `Loan.ClassifyAsNpa()`.
5. **Update Loan.OverdueEmiCount:** Recalculate denormalized count for each affected loan.

**Implementation Pattern:**
```csharp
public class EmiStatusUpdateJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmiStatusUpdateJob> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait for initial delay (until 00:30 UTC)
        await Task.Delay(CalculateInitialDelay(), stoppingToken);

        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            using var scope = _scopeFactory.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            try
            {
                await ProcessEmiStatusUpdatesAsync(unitOfWork, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "EMI status update job failed");
            }
        }
    }
}
```

**Corner Cases:**
- Job starts while previous run is still executing → `PeriodicTimer` handles this; it waits for the current tick handler to complete before scheduling the next
- Database unavailable → catch exception, log error, retry on next tick
- Thousands of EMIs to update → use `ExecuteUpdateAsync()` (EF Core 8+) for bulk updates without loading entities individually

### 13.3 Stale Payment Cleanup Job

**File:** `Infrastructure/Jobs/StalePaymentCleanupJob.cs`

**Schedule:** Runs every 15 minutes

**Action:** Find all Payments with Status == Initiated and `InitiatedAt < DateTime.UtcNow - 20 minutes`. Mark as Failed with reason "Order expired — user abandoned checkout."

**Why 20 minutes:** Razorpay orders expire after 15 minutes. Adding 5 minutes of buffer ensures we don't prematurely cancel a payment that's still being processed by Razorpay.

### 13.4 Notification Processor Job

**File:** `Infrastructure/Jobs/NotificationProcessorJob.cs`

**Schedule:** Runs every 30 seconds

**Action:**
1. Fetch up to 50 Queued notifications where `ScheduledFor <= DateTime.UtcNow` (or `ScheduledFor IS NULL`)
2. Also fetch Failed notifications where `RetryCount < MaxRetries`
3. For each: call `INotificationSender.SendAsync()`
4. Update status: Sent or Failed

**Corner Cases:**
- Multiple instances of the API running → use `SELECT TOP(50) ... WITH (UPDLOCK, ROWLOCK)` or a simple "leasing" pattern where the notification is marked as `Sending` before processing (prevents duplicate sends)
- SendGrid rate limit (100 emails/sec on free tier) → process in batches of 50 with small delay between batches

### 13.5 EMI Reminder Job

**File:** `Infrastructure/Jobs/EmiReminderJob.cs`

**Schedule:** Runs daily at 09:00 UTC (14:30 IST)

**Action:**
1. Find all EMIs with `DueDate == today + 3 days` and `Status == Upcoming`
2. For each, queue an EmiReminder notification
3. Find all EMIs with `Status == Overdue` and no OverdueAlert notification sent in the last 7 days
4. Queue OverdueAlert notification

**Corner Cases:**
- EMI paid between job scheduling and execution → check status before queuing notification
- Notification already queued for this EMI today → deduplicate by checking existing notifications with same `RelatedEntityId` and `Type` and `CreatedAtUtc > today`

### 13.6 Disbursement Polling Job

**File:** `Infrastructure/Jobs/DisbursementPollingJob.cs`

**Schedule:** Runs every 30 minutes

**Action:**
1. Find all DisbursementTransfers with Status == Processing
2. For each, call `IRazorpayService.GetTransferDetailAsync(transferId)`
3. If completed → update: Status → Completed, set UTR, call `Loan.MarkDisbursed()`, queue notification
4. If failed → update: Status → Failed, set reason

**Corner Cases:**
- Razorpay API rate limit → process sequentially with 500ms delay between calls
- Transfer stuck in Processing for >24 hours → log warning, alert admin

### 13.7 Job Configuration

```json
{
  "BackgroundJobs": {
    "EmiStatusUpdate": {
      "Enabled": true,
      "RunAtUtc": "00:30"
    },
    "StalePaymentCleanup": {
      "Enabled": true,
      "IntervalMinutes": 15,
      "StaleThresholdMinutes": 20
    },
    "NotificationProcessor": {
      "Enabled": true,
      "IntervalSeconds": 30,
      "BatchSize": 50
    },
    "EmiReminder": {
      "Enabled": true,
      "RunAtUtc": "09:00",
      "ReminderDaysBefore": 3
    },
    "DisbursementPolling": {
      "Enabled": true,
      "IntervalMinutes": 30
    }
  }
}
```

All jobs can be disabled via configuration for testing environments.

---

*Continue to [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) for API endpoints, error handling, and frontend screens.*
