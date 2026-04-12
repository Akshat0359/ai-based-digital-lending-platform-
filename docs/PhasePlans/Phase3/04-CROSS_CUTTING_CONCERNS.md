# Phase 3: Cross-Cutting Concerns

> **Part 4 of 4** — Covers Security, Database Seeding, Testing Strategy, Performance & Scalability, Observability & Monitoring, Implementation Order, Corner Cases & Known Risks, Recommendations, and Glossary.
>
> **Prerequisite:** Read Parts 1–3 first.

---

## Table of Contents

18. [Security Considerations](#18-security-considerations)
19. [Database Seeding & Initial Data](#19-database-seeding--initial-data)
20. [Testing Strategy](#20-testing-strategy)
21. [Performance & Scalability](#21-performance--scalability)
22. [Observability & Monitoring](#22-observability--monitoring)
23. [Implementation Order & Dependencies](#23-implementation-order--dependencies)
24. [Corner Cases & Known Risks](#24-corner-cases--known-risks)
25. [Recommendations](#25-recommendations)
26. [Glossary](#26-glossary)

---

## 18. Security Considerations

### 18.1 Razorpay Key Management

| Key | Storage | Usage |
|---|---|---|
| `KeyId` (public) | `appsettings.json` (non-secret) | Passed to client for Checkout JS initialization |
| `KeySecret` | User Secrets (dev) / Key Vault (prod) | Server-side only — order creation, payment verification |
| `WebhookSecret` | User Secrets (dev) / Key Vault (prod) | Server-side only — webhook signature verification |

**Rules:**
- `KeySecret` and `WebhookSecret` MUST NEVER appear in `appsettings.json`, logs, API responses, or source code
- Use `IOptions<RazorpayOptions>` pattern with `Configure<T>` binding
- In production, use Azure Key Vault references or environment variables
- Rotate `WebhookSecret` quarterly — update both Razorpay dashboard and application config simultaneously

### 18.2 Webhook Endpoint Security

The `POST /payments/webhook` endpoint is publicly accessible (no JWT auth). Security relies on:

1. **HMAC-SHA256 Signature Verification:** Every incoming request must have a valid `X-Razorpay-Signature` header
2. **Constant-Time Comparison:** Use `CryptographicOperations.FixedTimeEquals()` — NEVER use `==` for signature comparison (timing attack vulnerability)
3. **Request Body Integrity:** Compute HMAC over the exact raw request body. Do NOT parse/re-serialize before verification.
4. **IP Allowlisting (Optional — Production):** Razorpay webhooks originate from specific IP ranges. Add firewall rules if infrastructure supports it.
5. **Rate Limiting:** Apply rate limit (100 req/min per IP) to prevent abuse
6. **Logging:** Log all signature failures with: IP address, User-Agent, timestamp, RazorpayOrderId (if parseable). Do NOT log the raw body (may contain PII).

### 18.3 Payment Data Security

| Data | Sensitivity | Handling |
|---|---|---|
| `RazorpaySignature` | High — cryptographic proof | Store in DB for audit. NEVER expose in API responses. |
| `RazorpayPaymentId` | Medium — support reference | Expose to owner and admin only. |
| `BeneficiaryAccountNumber` | High — bank account | Mask in all API responses: `XXXXXX7890`. Store encrypted at rest. |
| `BeneficiaryIfsc` | Low — public info | No masking needed. |
| `GatewayFee`, `GatewayTax` | Low — operational | Admin only. |
| Payment amounts | Low — financial data | Owner and admin only. |
| `OrchestrationAudit` (JSON) | Medium — internal detail | Admin only (for debugging). Never in user-facing API. |

### 18.4 Bank Statement Security

- Uploaded files stored with UUID names (via `IDocumentStorageService`)
- Original filenames stored for display only — never used for file system operations
- Files deleted from storage when TransactionLog is soft-deleted (cascade cleanup job)
- File content is parsed and stored as structured data. After parsing, the original file is retained for audit but could be deleted after a retention period (configurable).
- **PII in bank statements:** Transaction descriptions may contain names, phone numbers, UPI IDs. These are stored as-is in `TransactionRecord.Description`. Consider masking UPI VPAs in future versions.

### 18.5 Notification Security

- Email templates must be sanitised to prevent HTML injection (user data inserted into templates)
- Use parameterised templates, not string concatenation
- Never include full account numbers, passwords, or sensitive tokens in emails
- Password reset links (if referenced) must be time-limited and single-use
- SMS content must not include OTPs or sensitive data (SMS is not encrypted)

### 18.6 Authorization Matrix (Phase 3 Additions)

| Resource | Action | User (Owner) | User (Other) | Admin |
|---|---|---|---|---|
| Payment | Create (Pay EMI) | ✅ (own loan) | ❌ | ❌ |
| Payment | View | ✅ (own) | ❌ | ✅ |
| Payment | Refund | ❌ | ❌ | ✅ |
| Payment | Reconcile | ❌ | ❌ | ✅ |
| Disbursement | View | ✅ (own loan) | ❌ | ✅ |
| Disbursement | Initiate | ❌ | ❌ | ✅ |
| Auto-Debit | Setup/Cancel | ✅ (own loan) | ❌ | ❌ |
| Auto-Debit | View | ✅ (own loan) | ❌ | ✅ |
| Transaction Log | Upload | ✅ | ❌ | ❌ |
| Transaction Log | View | ✅ (own) | ❌ | ✅ |
| Transaction Record | View/Override | ✅ (own log) | ❌ | ✅ |
| Financial Statement | View | ✅ (own) | ❌ | ✅ |
| Notification | View | ✅ (own) | ❌ | ✅ |
| Webhook | Process | N/A | N/A | N/A (signature auth) |

### 18.7 New Authorization Policies

```
New Permissions:
    ManagePayments = 65536
    ManageDisbursements = 131072
    ManageAnalytics = 262144
    ManageNotifications = 524288

Policy Mappings:
    "CanManagePayments" → ManagePayments
    "CanManageDisbursements" → ManageDisbursements
    "CanViewBorrowerAnalytics" → ManageAnalytics
    "CanManageNotifications" → ManageNotifications

Role-Permission Mappings:
    Administrator → all new permissions
    Manager → ManagePayments, ManageDisbursements, ManageAnalytics
    User → (no admin permissions — accesses own data via owner checks)
```

### 18.8 Input Sanitisation

- All Razorpay IDs (order_id, payment_id) must be validated against pattern `^[a-zA-Z0-9_]+$` before use
- Bank statement file names sanitised (strip path separators, special characters)
- Category names validated against known list (prevent injection via category override)
- Notification body content: if user-provided data is included, HTML-encode it

---

## 19. Database Seeding & Initial Data

### 19.1 Payment-Related Seed Data

No payment seed data needed — payments are created at runtime.

### 19.2 Notification Template Seed Data (Optional)

If using DB-stored templates instead of file-based:

| Type | Channel | Subject Template | Body Template |
|---|---|---|---|
| PaymentConfirmation | Email | "Payment of ₹{{Amount}} received" | See 02-APPLICATION_AND_INFRASTRUCTURE §12.4 |
| EmiReminder | Email | "EMI of ₹{{Amount}} due on {{DueDate}}" | ... |
| OverdueAlert | Email | "⚠️ EMI overdue — Loan {{LoanNumber}}" | ... |

**Recommendation:** Use file-based templates (embedded resources or `.cshtml` files) rather than DB-stored templates. This allows version control and code review of template changes.

### 19.3 Categorisation Rules Seed Data (Optional)

The `TransactionCategorizationEngine` uses a hardcoded rules list. If rules need to be admin-configurable in the future, create a `CategoryRules` table. For Phase 3, hardcoded rules are sufficient.

### 19.4 Migration Order

```
1. AddPaymentEntities (Migration)
   - Creates: Payment, PaymentStatusHistory, DisbursementTransfer, AutoDebitMandate tables
   - Creates: PaymentNumberSeq sequence
   - Adds indexes and constraints

2. AddAnalyticsEntities (Migration)
   - Creates: TransactionLog, TransactionRecord, FinancialStatement tables
   - Adds indexes and constraints

3. AddNotificationEntity (Migration)
   - Creates: Notification table
   - Adds indexes

4. AddBorrowerBankFields (Migration)
   - Adds: BankAccountNumber, BankAccountIfsc, BankName columns to Borrower table
   - These are needed for pre-filling disbursement forms
```

---

## 20. Testing Strategy

### 20.1 Unit Tests

| Test Class | What to Test | Key Assertions |
|---|---|---|
| **Payment Domain** | | |
| `PaymentTests` | State transitions: Initiated→Processing→Captured | Status changes correctly; Razorpay fields set |
| `PaymentTests` | Idempotent capture (same RazorpayPaymentId) | No error on second call; no state change |
| `PaymentTests` | Invalid transitions: Captured→Processing | Throws `InvalidOperationException` |
| `PaymentTests` | Refund: amount <= payment amount | Succeeds; status → Refunded |
| `PaymentTests` | Refund: amount > payment amount | Throws validation error |
| `DisbursementTransferTests` | State transitions | Initiated→Processing→Completed; UTR set |
| `AutoDebitMandateTests` | Full lifecycle | Created→Authenticated→Active→Cancelled |
| `AutoDebitMandateTests` | Expire on loan close | Active→Expired transition |
| **Analytics Domain** | | |
| `TransactionLogTests` | Parse status transitions | Pending→Parsing→Parsed; error states |
| `TransactionRecordTests` | Category override | UserCategoryOverride takes precedence |
| `FinancialStatementTests` | Generate from transactions | Correct income/expense totals |
| `FinancialStatementTests` | Zero income | SavingsRate = 0 (not infinity/NaN) |
| `FinancialStatementTests` | Single month | MonthlyTrends has 1 entry; stability score = null |
| `FinancialStatementTests` | Transfers excluded | Transfer transactions excluded from income/expense totals |
| **Categorisation** | | |
| `CategorizationEngineTests` | Known keywords | "salary credit" → "Salary Income" |
| `CategorizationEngineTests` | Case insensitivity | "SALARY CREDIT" → "Salary Income" |
| `CategorizationEngineTests` | No match | "xyz random" → "Other" with confidence 0.5 |
| `CategorizationEngineTests` | Priority order | "EMI for home loan" → "EMI / Loan" (not "Transfer") |
| **Recurrence** | | |
| `RecurrenceDetectorTests` | Monthly pattern | 3 transactions 30 days apart → IsRecurring, "Monthly" |
| `RecurrenceDetectorTests` | Weekly pattern | 4 transactions 7 days apart → IsRecurring, "Weekly" |
| `RecurrenceDetectorTests` | Irregular | 3 transactions with irregular intervals → not recurring |
| **Razorpay** | | |
| `RazorpaySignatureTests` | Valid signature | Known test vector from Razorpay docs → returns true |
| `RazorpaySignatureTests` | Invalid signature | Tampered data → returns false |
| `RazorpaySignatureTests` | Timing-safe comparison | Verify `CryptographicOperations.FixedTimeEquals` is used |
| `RazorpayServiceTests` | Amount conversion | ₹100.50 → 10050 paise |
| `RazorpayServiceTests` | Order creation | Mock HttpClient → correct request body, parsed response |
| `RazorpayServiceTests` | Error parsing | Razorpay error JSON → `RazorpayApiException` |
| **Parsers** | | |
| `CsvParserTests` | HDFC format | Known HDFC CSV → correct transactions |
| `CsvParserTests` | SBI format | Known SBI CSV → correct transactions |
| `CsvParserTests` | Missing columns | CSV without Date column → ParseError |
| `CsvParserTests` | Empty file | → 0 rows, no errors |
| `CsvParserTests` | Mixed date formats | Multiple date formats → all parsed correctly |
| `ExcelParserTests` | Standard XLSX | → correct transactions |
| `ExcelParserTests` | Header on row 3 | Detect header → still parse correctly |
| `PdfParserTests` | Digital PDF | → extracted transactions |
| `PdfParserTests` | Scanned PDF | → ParseError "scanned/image PDF" |
| **Handlers** | | |
| `CreatePaymentOrderHandlerTests` | Happy path | Creates Payment, calls Razorpay, returns order |
| `CreatePaymentOrderHandlerTests` | EMI already paid | Returns error |
| `CreatePaymentOrderHandlerTests` | Concurrent payment | Returns 409 |
| `ProcessWebhookHandlerTests` | payment.captured | Updates Payment, EMI, Loan, queues notification |
| `ProcessWebhookHandlerTests` | Duplicate webhook | Idempotent — returns success without processing |
| `ProcessWebhookHandlerTests` | Invalid signature | Returns failure |
| `UploadTransactionLogHandlerTests` | CSV upload + parse | Creates log, records, statement |
| `UploadTransactionLogHandlerTests` | File too large | Validation error |
| **Notification** | | |
| `NotificationTests` | State transitions | Queued→Sending→Sent |
| `NotificationTests` | Retry on failure | Failed with RetryCount < MaxRetries → can retry |
| `NotificationTests` | Max retries exceeded | Failed permanently |

### 20.2 Integration Tests

| Test Class | Flow | Assertions |
|---|---|---|
| **Payment Flow** | | |
| `EmiPaymentFlowTests` | Create order → verify (mock webhook) → EMI marked Paid | Payment.Status == Captured; Emi.Status == Paid; Loan.OutstandingPrincipal decreased |
| `EmiPaymentFlowTests` | Create order → webhook: payment.failed | Payment.Status == Failed; EMI still Due |
| `EmiPaymentFlowTests` | Create order → duplicate webhook | Second call returns 200; no duplicate records |
| `EmiPaymentFlowTests` | Last EMI paid → loan auto-closed | Loan.Status == Closed; all EMIs Paid or Waived |
| `EmiPaymentFlowTests` | Overdue EMI with late fee | Late fee included in payment amount |
| `ForeclosureFlowTests` | Create foreclosure order → capture | Loan.Status == Closed; remaining EMIs Waived |
| `DisbursementFlowTests` | Admin initiates disbursement | DisbursementTransfer created; Loan.Status transitions |
| `RefundFlowTests` | Admin refunds captured payment | Payment.Status == Refunded; EMI reverted to Due |
| **Analytics Flow** | | |
| `TransactionUploadFlowTests` | Upload CSV → parse → get statement | TransactionLog.ParseStatus == Parsed; FinancialStatement generated |
| `TransactionUploadFlowTests` | Upload bad CSV → partial parse | ParseStatus == PartiallyParsed; errors returned |
| `TransactionUploadFlowTests` | Upload PDF → parse fails | ParseStatus == Failed; error message |
| `CategoryOverrideFlowTests` | Override category → statement regenerated | FinancialStatement totals recalculated |
| **Webhook Security** | | |
| `WebhookSecurityTests` | Valid signature → 200 OK | Processed successfully |
| `WebhookSecurityTests` | Invalid signature → 400 | Rejected; security alert logged |
| `WebhookSecurityTests` | Missing signature header → 400 | Rejected |
| **Authorization** | | |
| `PaymentAuthorizationTests` | User pays own EMI → success | 200 OK |
| `PaymentAuthorizationTests` | User pays other's EMI → 403 | Forbidden |
| `PaymentAuthorizationTests` | Non-admin tries refund → 403 | Forbidden |
| `AnalyticsAuthorizationTests` | User views own statement → success | 200 OK |
| `AnalyticsAuthorizationTests` | User views other's statement → 403 | Forbidden |
| `AnalyticsAuthorizationTests` | Admin views any statement → success | 200 OK |

### 20.3 API Client Tests

Add to `VelocityCredit.ApiClient`:

| Test | Description |
|---|---|
| `PaymentsApiClientTests` | `CreatePaymentOrderAsync()` → correct HTTP call, deserialization |
| `PaymentsApiClientTests` | `VerifyPaymentAsync()` → handles success and failure responses |
| `PaymentsApiClientTests` | `GetPaymentHistoryAsync()` → correct pagination handling |
| `AnalyticsApiClientTests` | `UploadTransactionLogAsync()` → multipart upload, response parsing |
| `AnalyticsApiClientTests` | `GetFinancialStatementAsync()` → correct deserialization of complex DTO |

### 20.4 UI Tests

| Test | Description |
|---|---|
| `PayEmiPageTests` | Pay button renders; loading state shown during order creation |
| `PayEmiPageTests` | Overdue EMI shows warning alert with late fee |
| `PaymentHistoryTests` | Data grid renders; filters work; status chips correct colors |
| `UploadPageTests` | File upload component renders; drag-and-drop accessible; file type validation |
| `TransactionViewerTests` | Data grid renders; category edit triggers API call |
| `FinancialStatementTests` | Charts render; overview cards show correct values |
| `DisbursementStatusTests` | Timeline renders correct steps |

### 20.5 Test Data Fixtures

Create `PaymentTestFixture`:
- Pre-seeded: Active Loan with 12 EMIs (some Paid, some Due, some Overdue)
- Pre-seeded: Verified Borrower with bank details
- Helper: `CreatePaymentOrderAsync(emiId)` — creates order and returns result
- Helper: `SimulateWebhookAsync(orderId, paymentId)` — simulates Razorpay webhook callback

Create `AnalyticsTestFixture`:
- Pre-seeded: Sample CSV file in test resources
- Helper: `UploadAndParseAsync(fileName)` — uploads file and returns parse result

### 20.6 Test Bank Statement Files

Include sample bank statement files in `tests/TestData/BankStatements/`:

```
tests/TestData/BankStatements/
    hdfc_sample.csv         (50 transactions, HDFC format)
    sbi_sample.csv          (30 transactions, SBI format)
    icici_sample.xlsx       (40 transactions, ICICI format)
    generic_sample.csv      (20 transactions, generic format)
    empty.csv               (headers only, 0 transactions)
    bad_format.csv          (missing columns)
    mixed_dates.csv         (multiple date formats)
    large_file.csv          (5000 transactions — performance test)
    sample_statement.pdf    (digital PDF — if available)
```

**Note:** Use realistic but synthetic data. Do NOT include real bank statements in the repository.

---

## 21. Performance & Scalability

### 21.1 Query Performance

| Query | Expected Volume | Optimization |
|---|---|---|
| Payment history (per user) | ~100-500 per borrower | Index on `(BorrowerId, Status)` + pagination |
| Webhook payment lookup | Every payment event | Unique filtered index on `RazorpayOrderId` — O(1) lookup |
| Stale payment cleanup | Periodic (every 15 min) | Index on `(Status, InitiatedAt)` — efficient scan for Initiated payments |
| Transaction records (per log) | Up to 10,000 per upload | Index on `TransactionLogId` + server-side pagination |
| Financial statement | 1 per log | Unique index on `TransactionLogId` — direct lookup |
| Notification queue | Polled every 30 sec | Index on `(Status, ScheduledFor)` — efficient queue polling |
| Overdue EMI scan (daily job) | Across all active loans | Index on `(DueDate, Status)` from Phase 2 |

### 21.2 Webhook Performance

Razorpay webhook has a **5-second timeout**. The webhook handler must complete within this window.

**Strategies:**
- All heavy work (notification sending, PDF generation) is queued, not synchronous
- DB operations are batched in a single SaveChanges call
- No external HTTP calls during webhook processing (Razorpay details already in the event payload)
- If DB is slow, consider: read Payment by RazorpayOrderId (indexed), update in single transaction

**Load Testing Target:** Webhook endpoint should handle 100 concurrent webhook calls without degradation (simulating Razorpay retry storms).

### 21.3 File Upload Performance

- **Max file size:** 10 MB (enforced at Kestrel level via `RequestSizeLimit`)
- **Streaming:** Use `IFormFile` streaming (not buffering entire file in memory)
- **Parsing:** Parsers process rows sequentially via `IAsyncEnumerable` where possible
- **Bulk Insert:** Use `AddRangeAsync()` for batch insert of transaction records (up to 10,000)
- **Timeout:** Set parsing timeout to 60 seconds. Kill parser if exceeded.

### 21.4 Caching Strategy

| Data | Cache | TTL | Invalidation |
|---|---|---|---|
| Razorpay KeyId (public) | In-memory | Application lifetime | Restart on change |
| Financial Statement (per user) | No cache | — | Regenerated on category override |
| Categorisation rules | Singleton (in-memory) | Application lifetime | Hardcoded; restart to change |
| Notification templates | In-memory | 1 hour | Automatic TTL |
| Payment history | No cache | — | Changes on every payment |

### 21.5 Bulk Operations

- **Transaction record insert:** Up to 10,000 records per upload. Use `context.BulkInsertAsync()` if EF Core `AddRangeAsync` is too slow (consider `EFCore.BulkExtensions` NuGet package).
- **EMI status update (daily job):** Use `ExecuteUpdateAsync()` for bulk updates:
  ```csharp
  await context.Emis
      .Where(e => e.DueDate <= today && e.Status == EmiStatus.Upcoming)
      .ExecuteUpdateAsync(e => e.SetProperty(x => x.Status, EmiStatus.Due));
  ```
- **Notification batch processing:** Fetch 50 at a time, process sequentially, save batch.

---

## 22. Observability & Monitoring

### 22.1 Structured Logging

| Event | Level | Data |
|---|---|---|
| Payment order created | Information | PaymentNumber, LoanNumber, Amount, EmiId |
| Razorpay order created | Information | RazorpayOrderId, Amount, Receipt |
| Payment captured (webhook) | Information | PaymentNumber, RazorpayPaymentId, Amount, Method |
| Payment failed (webhook) | Warning | PaymentNumber, RazorpayOrderId, FailureReason |
| Webhook signature invalid | Warning | IP, UserAgent, OrderId (if parseable) |
| Duplicate webhook (idempotent skip) | Debug | RazorpayPaymentId |
| Disbursement initiated | Information | LoanNumber, Amount, BeneficiaryName |
| Disbursement completed (UTR received) | Information | LoanNumber, UtrNumber |
| Disbursement failed | Error | LoanNumber, FailureReason |
| Auto-debit mandate activated | Information | LoanNumber, MandateId, NextDebitDate |
| Auto-debit charge failed | Warning | LoanNumber, MandateId, FailureReason |
| Transaction log uploaded | Information | FileName, FileSize, UserId |
| Transaction log parsed | Information | LogId, RecordCount, ParseDurationMs |
| Transaction log parse failed | Warning | LogId, FileName, ErrorDetails |
| Financial statement generated | Information | LogId, TotalIncome, TotalExpenses, SavingsRate |
| Notification queued | Debug | Type, Channel, Recipient, RelatedEntityId |
| Notification sent | Information | NotificationId, Channel, ExternalId |
| Notification send failed | Warning | NotificationId, Channel, FailureReason, RetryCount |
| Stale payment cleaned up | Information | PaymentNumber, InitiatedAt, AgeMinutes |
| EMI status batch updated | Information | UpcomingToDue: N, DueToOverdue: M |
| Loan classified as NPA | Warning | LoanNumber, DaysOverdue |

### 22.2 Health Checks

Extend existing health checks:

| Check | Type | Description |
|---|---|---|
| Razorpay API | HTTP | `GET /v1/` with basic auth → 200 OK |
| SendGrid API | HTTP | `GET /v3/user/email` → 200 OK |
| Notification queue depth | Custom | Alert if queued notifications > 1000 |
| Stale payments | Custom | Alert if any Payment in Initiated status for > 1 hour |

### 22.3 OpenTelemetry Metrics

| Metric | Type | Description |
|---|---|---|
| `velocity.payments.created` | Counter | Payments created (by type: EMI, Foreclosure) |
| `velocity.payments.captured` | Counter | Payments successfully captured |
| `velocity.payments.failed` | Counter | Payments failed (by reason category) |
| `velocity.payments.refunded` | Counter | Payments refunded |
| `velocity.payments.webhook_processed` | Counter | Webhooks processed (by event type) |
| `velocity.payments.webhook_duration_ms` | Histogram | Webhook processing time |
| `velocity.disbursements.initiated` | Counter | Disbursements initiated |
| `velocity.disbursements.completed` | Counter | Disbursements completed |
| `velocity.analytics.uploads` | Counter | Bank statements uploaded |
| `velocity.analytics.parse_duration_ms` | Histogram | Parse time by file type |
| `velocity.analytics.transactions_parsed` | Counter | Total transaction records parsed |
| `velocity.notifications.sent` | Counter | Notifications sent (by channel) |
| `velocity.notifications.failed` | Counter | Notifications failed (by channel) |
| `velocity.notifications.queue_depth` | Gauge | Current notification queue depth |

### 22.4 Alerts (Production)

| Alert | Condition | Severity |
|---|---|---|
| Webhook failures | > 5 signature failures in 10 min | High (potential attack) |
| Payment gateway unreachable | Razorpay health check failing | Critical |
| Stale payments accumulating | > 20 Initiated payments older than 30 min | Medium |
| Notification queue backing up | Queue depth > 500 for > 10 min | Medium |
| Disbursement stuck in Processing | > 24 hours in Processing state | High |
| NPA detection | Any loan classified as NPA | High (business alert) |

---

## 23. Implementation Order & Dependencies

### Phase 3 Sub-Phase Ordering

```
Sub-Phase 3A: Domain & Enums (Week 1)
    1. Create all new enums: PaymentStatus, PaymentType, DisbursementStatus,
       MandateStatus, ReconciliationStatus, ParseStatus, FileFormat,
       TransactionType, NotificationChannel, NotificationType, NotificationStatus
    2. Create Payment entity with domain methods
    3. Create PaymentStatusHistory entity
    4. Create DisbursementTransfer entity with domain methods
    5. Create AutoDebitMandate entity with domain methods
    6. Create TransactionLog entity with domain methods
    7. Create TransactionRecord entity with domain methods
    8. Create FinancialStatement entity with Generate() factory method
    9. Create Notification entity with domain methods
    10. Create PaymentOrchestrationContext value object
    11. Create EmiPaymentRequest value object
    12. Write unit tests for ALL domain entities (state transitions, validations)

Sub-Phase 3B: Infrastructure — Data Access (Week 1-2)
    13. Create EF Core configurations for all Phase 3 entities
    14. Add DbSet properties to ApplicationDbContext
    15. Create repository interfaces in Application/Abstractions/
    16. Implement repositories in Infrastructure/Repositories/
    17. Update IUnitOfWork and UnitOfWork with new repository properties
    18. Create database migrations (4 migrations in order)
    19. Run migrations and verify schema

Sub-Phase 3C: Infrastructure — External Services (Week 2-3)
    20. Implement RazorpayOptions configuration class
    21. Implement IRazorpayService and RazorpayService
    22. Write unit tests for Razorpay signature verification
    23. Write integration tests with Razorpay test mode
    24. Implement CsvTransactionParser
    25. Implement ExcelTransactionParser
    26. Implement PdfTransactionParser
    27. Implement TransactionParserResolver
    28. Implement TransactionCategorizationEngine
    29. Implement RecurrenceDetector
    30. Write unit tests for all parsers with sample bank statement files
    31. Write unit tests for categorisation engine
    32. Implement INotificationSender (LoggingNotificationSender for dev, SendGridNotificationSender for prod)

Sub-Phase 3D: Application Layer — Handlers (Week 3-4)
    33. Create DTOs in Contracts/Payments/ and Contracts/Analytics/
    34. Create PaymentMappings and AnalyticsMappings
    35. Implement TransactionBehavior (if not done in Phase 2)
    36. Implement IdempotencyBehavior
    37. Register new pipeline behaviours in Program.cs
    38. Implement CreatePaymentOrderCommand handler
    39. Implement VerifyPaymentCommand handler
    40. Implement ProcessWebhookCommand handler (most complex — payment.captured, payment.failed, subscription.charged)
    41. Implement InitiateDisbursementCommand handler
    42. Implement SetupAutoDebitCommand handler
    43. Implement CancelAutoDebitCommand handler
    44. Implement InitiateRefundCommand handler
    45. Implement CompleteForeclosurePaymentCommand handler
    46. Implement UploadTransactionLogCommand handler
    47. Implement OverrideCategoryCommand handler
    48. Implement QueueNotificationCommand handler
    49. Implement ProcessNotificationQueueCommand handler
    50. Implement all payment queries (5 queries)
    51. Implement all analytics queries (6 queries)
    52. Create FluentValidation validators for all commands
    53. Write unit tests for all handlers (mock repositories, mock Razorpay)

Sub-Phase 3E: API Layer (Week 4-5)
    54. Create PaymentsController (8 endpoints)
    55. Create AnalyticsController (8 endpoints)
    56. Create DisbursementController or add to existing controller
    57. Create AutoDebitController (4 endpoints)
    58. Add payment admin endpoints to AdminApi (8 endpoints)
    59. Add analytics admin endpoints to AdminApi (2 endpoints)
    60. Update Dashboard endpoint with Phase 3 data
    61. Update Admin Dashboard stats
    62. Add rate limiting policies
    63. Add new authorization permissions and policies
    64. Write integration tests for all endpoints
    65. Write webhook security tests

Sub-Phase 3F: Background Jobs (Week 5)
    66. Implement EmiStatusUpdateJob
    67. Implement StalePaymentCleanupJob
    68. Implement NotificationProcessorJob
    69. Implement EmiReminderJob
    70. Implement DisbursementPollingJob
    71. Register all jobs in Program.cs with configuration
    72. Write unit tests for job logic (mock dependencies, verify behaviour)

Sub-Phase 3G: Frontend — Payment Screens (Week 5-6)
    73. Create Razorpay Checkout JS interop (razorpay-checkout.js + RazorpayInterop.cs)
    74. Create Pay EMI page
    75. Create Payment Success page
    76. Create Payment Failed page
    77. Create Payment History page
    78. Create Payment Receipt page (print-friendly)
    79. Create Auto-Debit Setup page
    80. Create Disbursement Status page
    81. Update Dashboard with payment widgets
    82. Update sidebar navigation

Sub-Phase 3H: Frontend — Analytics Screens (Week 6-7)
    83. Create Upload Transaction Log page
    84. Create Transaction Viewer page (with inline category edit)
    85. Create Smart Financial Statement page (with charts)
    86. Create Income Analysis page
    87. Create Expense Analysis page
    88. Create Savings Analysis page
    89. Update Dashboard with financial health widget
    90. Write UI tests for all new pages
```

### Dependency Graph

```
Enums ← Entities ← EF Configs ← Migrations
                 ← Repository Interfaces ← Repository Implementations ← UnitOfWork
                                          ← Razorpay Service ← Payment Command Handlers
                                          ← Parsers ← Analytics Command Handlers
                                          ← Notification Service
                                             ← Query Handlers ← API Controllers ← Frontend Pages

TransactionBehavior ← IdempotencyBehavior ← Command Handlers

Background Jobs depend on: Repositories, Razorpay Service, Notification Service

DTOs (can be built in parallel with handlers)
Tests (at each sub-phase)
```

### Critical Path

```
Entities → EF Configs → Migrations → Repositories → UoW
    → Razorpay Service → CreatePaymentOrderHandler → ProcessWebhookHandler
    → PaymentsController → Pay EMI Page

This is the minimum viable payment flow and should be the first priority.
```

---

## 24. Corner Cases & Known Risks

### 24.1 Critical Corner Cases

| # | Scenario | Risk | Mitigation |
|---|---|---|---|
| 1 | Razorpay webhook arrives before client verify call | Client verify sees Processing status | Check if already Captured → return success immediately |
| 2 | Double webhook delivery (Razorpay retry) | Duplicate EMI payment | 3-layer idempotency: Receipt, DB unique constraint, deduplication check |
| 3 | Payment captured but DB update fails | Razorpay shows paid, EMI still Due | Webhook retry (up to 5 times). Daily reconciliation job detects mismatches. |
| 4 | User closes browser during Razorpay checkout | Initiated payment left dangling | StalePaymentCleanupJob marks as Failed after 20 min |
| 5 | Concurrent payment for same EMI (two browser tabs) | Double payment possible | Check for existing Initiated/Processing payment before creating new order |
| 6 | Last EMI paid → loan should close automatically | Manual closure error-prone | `Loan.UpdateOutstandingAfterPayment()` checks if outstanding ≤ 0 → auto-close |
| 7 | Refund on last EMI → loan should reopen | Loan incorrectly shows Closed | Refund handler checks if loan was auto-closed by this payment → revert to Active |
| 8 | Disbursement initiated but bank account invalid | Money not sent, loan stuck in PendingDisbursement | Razorpay validates IFSC. Admin can retry with corrected details. |
| 9 | UTR not available for days (bank holiday) | Admin anxious about disbursement status | DisbursementPollingJob retries every 30 min. Show "Processing" with explanation to admin. |
| 10 | Auto-debit charge amount exceeds MaxAmount (due to late fee growth) | Razorpay auto-debit fails | Send notification to pay manually. Set MaxAmount with 10% buffer. |
| 11 | Auto-debit succeeds but webhook not received | EMI still shows Due | Process webhooks as primary. If reconciliation polling is needed, add a dedicated `SubscriptionChargePollingJob` for auto-debit/subscription charges instead of reusing `DisbursementPollingJob`. |
| 12 | CSV file with 10,000+ transactions | Memory pressure during parsing | Stream rows via IAsyncEnumerable. Process in batches of 1,000. |
| 13 | PDF bank statement is scanned image | PdfPig extracts no text | Detect empty text extraction → return clear error: "Scanned PDF not supported" |
| 14 | Two users upload same bank statement | Duplicate data in system | Allow it — different users may share an account (joint account). De-duplication is a future enhancement. |
| 15 | Category override on hundreds of transactions | Each triggers statement regeneration | Batch overrides and regenerate once. Or queue regeneration and debounce. |
| 16 | Notification queue grows faster than processor | Email backlog | Monitor queue depth. Scale processor batch size. Add more processor instances. |
| 17 | SendGrid rate limit hit | Emails delayed | Implement exponential backoff. Batch emails. Monitor SendGrid quota. |
| 18 | Razorpay API is down (maintenance) | Payment creation fails | Return user-friendly error. Enable circuit breaker. Show "Try again later." |
| 19 | Payment amount in paise conversion loses precision | ₹100.555 → 10055 or 10056 paise? | Round to 2 decimal places BEFORE converting to paise using `MoneyConstants.Round`: `checked((int)(MoneyConstants.Round(amount) * 100m))` |
| 20 | Loan foreclosure payment fails mid-transaction | Partial state: some EMIs waived, others not | TransactionBehavior wraps entire operation — full rollback on failure |

### 24.2 Known Risks

| Risk | Probability | Impact | Mitigation |
|---|---|---|---|
| Razorpay test mode limitations | Medium | Low | Some features (Routes, Subscriptions) have limited test mode. Document workarounds. |
| EPPlus licensing issues | Medium | Medium | Use ClosedXML (MIT) instead. Or purchase EPPlus commercial license. |
| PDF parsing fragility | High | Medium | Start with 3-4 bank formats. Fail gracefully. Allow user to re-categorise. |
| SendGrid free tier limits (100 emails/day) | Medium | Medium | Use paid tier for production. Queue notifications to spread delivery. |
| Background job conflicts on multi-instance deployment | Medium | High | Use database-level locking (`WITH (UPDLOCK)`) for notification queue. Consider distributed lock for EMI status job. |
| Razorpay webhooks over HTTPS only | Low | Low | Ensure production API has valid HTTPS certificate. Razorpay rejects HTTP. |
| Bank statement data quality | High | Medium | Parser handles many edge cases. PartiallyParsed status communicates quality to user. |

---

## 25. Recommendations

### 25.1 Architecture Recommendations

1. **Implement the webhook handler as the most critical piece of Phase 3.** The `ProcessWebhookCommand` is the central hub that connects Razorpay to the domain model. Get this right first, with comprehensive tests.

2. **Use a separate `PaymentsDbContext` (optional but recommended).** If the main `ApplicationDbContext` becomes too large, consider a bounded context split. Payment entities could use their own DbContext while sharing the same database. This is an optimization, not a requirement.

3. **Consider MediatR notifications for payment events.** When a payment is captured, publish `PaymentCapturedEvent` as an `INotification`. Separate handlers can then: (a) update EMI, (b) queue notification, (c) log audit trail — independently and testably.

4. **Implement a PaymentOrchestrationService (optional).** For complex orchestration logic (multiple Razorpay calls + DB updates), consider a dedicated service class rather than putting everything in the MediatR handler. The handler delegates to the service, which manages the PaymentOrchestrationContext.

5. **Add a Razorpay sandbox mock for integration tests.** Create a `FakeRazorpayService : IRazorpayService` that simulates order creation and signature generation without calling Razorpay. This makes integration tests fast and deterministic.

### 25.2 Data Modeling Recommendations

6. **Add bank details to Borrower entity.** The disbursement flow needs beneficiary bank account, IFSC, and name. These should be part of the Borrower profile (collected during KYC or added later). Migration 4 adds these columns.

7. **Store Razorpay webhook raw payloads.** Create a `WebhookLog` table (append-only) that stores the raw JSON body and signature of every webhook received. Invaluable for debugging and reconciliation. Can be cleaned up after 90 days.

8. **Use `DateTimeOffset` for payment timestamps.** Razorpay timestamps are in IST. Store as `DateTimeOffset` to preserve timezone info. Display in the user's timezone on the frontend.

9. **Consider a `PaymentLedger` view/table (future).** For accounting, a double-entry ledger (debit/credit entries per payment) is more robust than updating Loan.OutstandingPrincipal directly. Not needed for Phase 3 but worth designing for.

### 25.3 Security Recommendations

10. **Implement request logging for the webhook endpoint.** Log (at Info level): timestamp, IP, Razorpay event type, RazorpayOrderId, processing time. Do NOT log the raw body or signature.

11. **Add webhook replay protection.** Store processed `RazorpayPaymentId` values in a cache or Set. If a duplicate arrives within 5 minutes, skip without hitting the DB.

12. **Encrypt beneficiary bank account numbers at rest.** Use `IDataProtector` from ASP.NET Core Data Protection to encrypt `BeneficiaryAccountNumber`. Decrypt only when needed for disbursement or admin display.

13. **Do not rely on CORS for the webhook endpoint.** Razorpay webhooks are server-to-server calls, so browser-enforced CORS is irrelevant here. Instead, secure the webhook with Razorpay signature verification, replay protection/idempotency, request logging, rate limiting, and—if operationally feasible—network controls such as IP allowlisting or perimeter restrictions. Apply strict CORS only to browser-facing endpoints.

### 25.4 Testing Recommendations

14. **Create deterministic Razorpay test data.** Use known Razorpay test card numbers and UPI IDs (from Razorpay docs) for integration tests. Document these in the test README.

15. **Test the full webhook flow end-to-end.** Create an integration test that: (a) creates a payment order, (b) simulates a Razorpay webhook call with valid signature, (c) verifies EMI is marked Paid, (d) verifies notification is queued.

16. **Fuzz test the parsers.** Use random/malformed CSV, XLSX, and PDF files as input. Parsers must NEVER throw unhandled exceptions — always return ParseStatus = Failed with descriptive errors.

17. **Load test the webhook endpoint.** Simulate 100 concurrent webhook calls to verify the idempotency and concurrency handling works under stress.

### 25.5 Frontend Recommendations

18. **Pre-load Razorpay Checkout JS.** Add the Razorpay script tag to `index.html` so it's cached before the user reaches the payment page. Lazy loading causes a noticeable delay.

19. **Show real-time payment status.** After Razorpay checkout completes, poll the payment status endpoint every 2 seconds (up to 10 times) until status is Captured. Show a "Verifying payment..." state with progress indicator.

20. **Add skeleton loaders for chart data.** Financial statement charts take time to render. Show `MudSkeleton` placeholders while data loads.

21. **Support dark mode for charts.** MudBlazor supports dark mode. Ensure chart colors have sufficient contrast in both light and dark themes.

22. **Add "Download as CSV" to transaction viewer.** Users may want to export their categorised transactions for personal accounting. Implement client-side CSV generation from the loaded data.

### 25.6 Operational Recommendations

23. **Set up Razorpay webhook event subscriptions carefully.** In the Razorpay dashboard, subscribe ONLY to events the application handles: `payment.captured`, `payment.failed`, `subscription.charged`, `subscription.halted`, `transfer.processed`, `transfer.failed`. Unhandled events create noise.

24. **Implement a daily reconciliation job (Phase 5 prep).** Even though the full reconciliation dashboard is Phase 5, implement a basic daily check: compare payments in Captured status with Razorpay settlements API. Log mismatches. This catches webhook processing failures early.

25. **Monitor background job execution.** Log start/end time and item count for each job run. Alert if a job hasn't run in > 2× its expected interval.

26. **Plan for Razorpay API version upgrades.** Pin the Razorpay API version (`v1`) in the base URL. Test against new versions before upgrading.

---

## 26. Glossary

| Term | Definition |
|---|---|
| **Auto-Debit / e-Mandate** | Automatic recurring payment authorization (e-NACH or UPI AutoPay) allowing the lender to deduct EMI from borrower's bank account |
| **Captured** | Razorpay payment status indicating funds have been successfully deducted from the payer's account |
| **CorrelationId** | Unique identifier tracing a payment flow from initiation to completion across all services and logs |
| **Disbursement** | Transfer of approved loan funds from the lender to the borrower's bank account |
| **e-NACH** | Electronic National Automated Clearing House — India's electronic mandate system for recurring payments |
| **EMI** | Equated Monthly Installment — fixed monthly payment by borrower to lender |
| **Foreclosure** | Early closure of a loan before the end of tenure, paying off all outstanding principal + accrued interest + prepayment penalty |
| **HMAC-SHA256** | Hash-based Message Authentication Code using SHA-256. Used by Razorpay for signature verification |
| **Idempotency** | Property ensuring an operation can be applied multiple times without changing the result beyond the initial application. Critical for payment webhooks. |
| **IFSC** | Indian Financial System Code — 11-character alphanumeric code identifying a bank branch in India (format: XXXX0XXXXXX) |
| **NPA** | Non-Performing Asset — a loan where borrower has stopped making EMI payments for 90+ days |
| **Paise** | Indian sub-unit of currency. 1 Rupee = 100 Paise. Razorpay API uses paise for all amounts. |
| **ParseStatus** | Status of bank statement file processing: Pending → Parsing → Parsed / PartiallyParsed / Failed |
| **PdfPig** | Open-source .NET library for extracting text and content from PDF files |
| **Razorpay** | Indian payment gateway provider used for EMI collection, disbursement, and mandate management |
| **Razorpay Checkout JS** | Client-side JavaScript SDK that provides a payment popup for card/UPI/netbanking collection |
| **Razorpay Routes** | Razorpay API for transferring funds to third-party bank accounts (used for loan disbursement) |
| **Receipt** | Unique identifier sent to Razorpay during order creation. Used as idempotency key. Format: `vc-emi-{loanId}-{installmentNumber}` |
| **Reconciliation** | Process of matching internal payment records with Razorpay settlement reports to detect discrepancies |
| **SendGrid** | Email delivery service used for transactional emails (payment confirmations, reminders) |
| **UPI** | Unified Payments Interface — India's real-time payment system supporting instant mobile payments |
| **UTR** | Universal Transaction Reference — unique identifier for bank fund transfers in India, used as proof of disbursement |
| **Webhook** | Server-to-server HTTP callback from Razorpay notifying our system of payment events (captured, failed, etc.) |

---

*End of Phase 3 Implementation Guide. Return to [01-DOMAIN_AND_OVERVIEW.md](01-DOMAIN_AND_OVERVIEW.md) for the document index.*
