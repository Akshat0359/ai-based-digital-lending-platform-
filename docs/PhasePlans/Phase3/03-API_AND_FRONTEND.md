# Phase 3: API & Frontend Layer

> **Part 3 of 4** — Covers API Endpoints & Contracts, Error Handling & Edge Cases, Admin API Endpoints, and all 13 Frontend Screens & UX Flows.
>
> **Prerequisite:** Read [01-DOMAIN_AND_OVERVIEW.md](01-DOMAIN_AND_OVERVIEW.md) and [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) first.

---

## Table of Contents

14. [API Layer — Endpoints & Contracts](#14-api-layer--endpoints--contracts)
15. [API Layer — Error Handling & Edge Cases](#15-api-layer--error-handling--edge-cases)
16. [Admin API — Endpoints & Workflows](#16-admin-api--endpoints--workflows)
17. [Frontend — Screens & UX Flows](#17-frontend--screens--ux-flows)

---

## 14. API Layer — Endpoints & Contracts

### 14.1 Payment Endpoints (`PaymentsController`)

**File:** `VelocityCredit.Api/Controllers/PaymentsController.cs`

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/payments/create-order` | User | Create Razorpay order for EMI payment |
| `POST` | `/api/v1/payments/verify` | User | Client-side signature verification |
| `POST` | `/api/v1/payments/webhook` | None* | Razorpay webhook endpoint |
| `GET` | `/api/v1/payments/history` | User | Paginated payment history |
| `GET` | `/api/v1/payments/{id}` | User/Admin | Payment details |
| `GET` | `/api/v1/payments/{id}/receipt` | User | Payment receipt data |
| `POST` | `/api/v1/payments/foreclosure/create-order` | User | Create Razorpay order for foreclosure |
| `POST` | `/api/v1/payments/foreclosure/complete` | User | Complete foreclosure after payment |

\* Webhook endpoint has NO authentication middleware — it uses Razorpay signature verification instead.

**Request/Response DTOs:**

```
CreatePaymentOrderRequest {
    LoanId: Guid
    EmiId: Guid
    Amount: decimal
}

PaymentOrderResponse {
    PaymentId: Guid
    RazorpayOrderId: string
    Amount: decimal           // In rupees (UI displays this)
    AmountInPaise: int        // For Razorpay Checkout JS
    Currency: string
    Receipt: string
    KeyId: string             // Razorpay public key for Checkout JS initialization
    BorrowerName: string      // Pre-fill in checkout
    BorrowerEmail: string     // Pre-fill in checkout
    BorrowerPhone: string     // Pre-fill in checkout
}

VerifyPaymentRequest {
    RazorpayOrderId: string
    RazorpayPaymentId: string
    RazorpaySignature: string
}

PaymentVerificationResponse {
    IsValid: bool
    PaymentId: Guid
    Status: string            // "Captured" or "Processing" (webhook may not have arrived yet)
}

PaymentSummaryDto {
    Id: Guid
    PaymentNumber: string
    Amount: decimal
    Currency: string
    Status: PaymentStatus
    PaymentType: PaymentType
    PaymentMethod: string?
    LoanNumber: string
    EmiInstallmentNumber: int?
    CapturedAt: DateTime?
    CreatedAtUtc: DateTime
}

PaymentDetailDto {
    // All PaymentSummaryDto fields plus:
    RazorpayOrderId: string?
    RazorpayPaymentId: string?      // Exposed for support reference
    PaymentMethodDetail: string?
    FailureReason: string?
    RefundAmount: decimal?
    RefundedAt: DateTime?
    ReconciliationStatus: string
    StatusHistory: List<PaymentStatusHistoryDto>
    // Note: RazorpaySignature is NEVER exposed
}

PaymentReceiptDto {
    PaymentNumber: string
    Amount: decimal
    Currency: string
    PaymentDate: DateTime
    PaymentMethod: string
    LoanNumber: string
    BorrowerName: string
    EmiInstallmentNumber: int
    EmiDueDate: DateOnly
    PrincipalComponent: decimal
    InterestComponent: decimal
    LateFee: decimal
    RazorpayPaymentId: string
    Status: string
}
```

**Webhook Endpoint Details:**

```
POST /api/v1/payments/webhook

Headers:
    Content-Type: application/json
    X-Razorpay-Signature: <HMAC-SHA256 signature>

Body: Raw JSON (varies by event type)

Implementation Notes:
    1. Read raw body BEFORE model binding (use [FromBody] with raw string or Request.Body)
    2. Verify X-Razorpay-Signature header against raw body
    3. Parse event type from JSON
    4. Dispatch to ProcessWebhookCommand
    5. ALWAYS return 200 OK (even on idempotent skip) — Razorpay retries on non-2xx
    6. Return 400 ONLY for invalid signature (security alert)
    7. Log only safe, structured fields (for example: event type, order_id/payment_id, correlation/request ID, and processing outcome); do NOT log the full webhook payload. If deeper payload logging is ever required for troubleshooting, gate it behind a secure feature flag and allow it only in non-production environments after redaction review.
```

**Reading raw body for webhook:**
```csharp
[HttpPost("webhook")]
[AllowAnonymous]
public async Task<IActionResult> Webhook()
{
    using var reader = new StreamReader(Request.Body, Encoding.UTF8);
    var rawBody = await reader.ReadToEndAsync();
    var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();

    if (string.IsNullOrEmpty(signature))
        return BadRequest();

    using var document = JsonDocument.Parse(rawBody);
    var eventType = document.RootElement.TryGetProperty("event", out var eventProperty)
        ? eventProperty.GetString()
        : null;

    if (string.IsNullOrWhiteSpace(eventType))
        return BadRequest();

    var result = await _mediator.Send(new ProcessWebhookCommand(rawBody, signature, eventType));

    // Return 200 for successful processing (including idempotent skips)
    // Return 5xx for transient failures (DB outage, timeout) so Razorpay retries
    return result.IsSuccess ? Ok() : StatusCode(500);
}
```

### 14.2 Disbursement Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/disbursements/{loanId}` | User/Admin | Get disbursement status for a loan |

**Response:**

```
DisbursementTransferDto {
    Id: Guid
    LoanId: Guid
    Amount: decimal
    Status: DisbursementStatus
    UtrNumber: string?
    BeneficiaryName: string
    BeneficiaryAccountNumber: string     // Masked: "XXXX1234"
    BeneficiaryIfsc: string
    InitiatedAt: DateTime
    CompletedAt: DateTime?
    FailureReason: string?
}
```

**Account Number Masking:** The DTO always returns the masked version. Masking logic in the mapping layer:
```
MaskAccountNumber("1234567890") → "XXXXXX7890"  (show last 4 digits)
```

### 14.3 Auto-Debit Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/auto-debit/setup` | User | Set up e-mandate for a loan |
| `GET` | `/api/v1/auto-debit/{loanId}` | User | Get mandate status |
| `DELETE` | `/api/v1/auto-debit/{mandateId}` | User | Cancel mandate |
| `POST` | `/api/v1/auto-debit/webhook` | None | Razorpay subscription webhook |

**Request/Response:**

```
SetupAutoDebitRequest {
    LoanId: Guid
}

AutoDebitSetupResponse {
    MandateId: Guid
    AuthorizationUrl: string    // Redirect user to this URL to complete e-mandate auth
    Status: MandateStatus
}

AutoDebitMandateDto {
    Id: Guid
    LoanId: Guid
    Status: MandateStatus
    MaxAmount: decimal
    Frequency: string
    AuthType: string?
    BankAccountLast4: string?
    NextDebitDate: DateOnly?
    AuthenticatedAt: DateTime?
    ActivatedAt: DateTime?
    CancelledAt: DateTime?
    CancellationReason: string?
}
```

### 14.4 Analytics Endpoints (`AnalyticsController`)

**File:** `VelocityCredit.Api/Controllers/AnalyticsController.cs`

| Method | Route | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/analytics/upload` | User | Upload bank statement (multipart/form-data) |
| `GET` | `/api/v1/analytics/logs` | User | List uploaded transaction logs |
| `GET` | `/api/v1/analytics/logs/{logId}/transactions` | User | Get parsed transactions with filters |
| `GET` | `/api/v1/analytics/logs/{logId}/statement` | User/Admin | Get financial statement |
| `GET` | `/api/v1/analytics/logs/{logId}/income` | User | Income analysis |
| `GET` | `/api/v1/analytics/logs/{logId}/expenses` | User | Expense analysis |
| `GET` | `/api/v1/analytics/logs/{logId}/savings` | User | Savings analysis |
| `PUT` | `/api/v1/analytics/transactions/{id}/category` | User | Override transaction category |

**Upload Endpoint:**

```
POST /api/v1/analytics/upload
Content-Type: multipart/form-data

Fields:
    file: <binary>
    bankName: string (optional)

Response: TransactionLogDto {
    Id: Guid
    FileName: string
    ParseStatus: ParseStatus
    RecordCount: int
    BankName: string?
    ParseErrors: List<ParseErrorDto>?    // null if fully parsed
    FinancialStatementId: Guid?          // null if parse failed
    UploadedAt: DateTime
}
```

**Transaction Listing Endpoint:**

```
GET /api/v1/analytics/logs/{logId}/transactions?category=Salary&type=Credit&dateFrom=2026-01-01&dateTo=2026-03-31&page=1&pageSize=50

Response: PagedResult<TransactionRecordDto> {
    Items: [
        {
            Id: Guid
            TransactionDate: DateOnly
            Description: string
            Amount: decimal
            TransactionType: TransactionType
            Category: string
            SubCategory: string?
            EffectiveCategory: string     // UserCategoryOverride ?? Category
            IsRecurring: bool
            RecurrencePattern: string?
            RunningBalance: decimal?
            RowNumber: int
        }
    ],
    TotalCount: int
    PageNumber: int
    PageSize: int
}
```

**Category Override Endpoint:**

```
PUT /api/v1/analytics/transactions/{id}/category
Body: { "category": "Rent", "subCategory": "House Rent" }

Response: TransactionRecordDto (updated)

Note: After override, the parent FinancialStatement is automatically regenerated.
```

**Financial Statement Endpoint:**

```
GET /api/v1/analytics/logs/{logId}/statement

Response: FinancialStatementDto {
    Id: Guid
    PeriodStart: DateOnly
    PeriodEnd: DateOnly
    TotalIncome: decimal
    TotalExpenses: decimal
    NetSavings: decimal
    SavingsRate: decimal
    AverageMonthlyIncome: decimal
    AverageMonthlyExpenses: decimal
    IncomeBreakdown: Dictionary<string, decimal>     // Deserialised from JSON
    ExpenseBreakdown: Dictionary<string, decimal>
    MonthlyTrends: List<MonthlyTrendDto>
    TopExpenseCategories: List<CategoryAmountDto>
    IncomeStabilityScore: decimal?
    RecurringExpenseTotal: decimal?
    TransactionCount: int
    GeneratedAt: DateTime
}

MonthlyTrendDto {
    Month: string        // "2026-01"
    Income: decimal
    Expenses: decimal
    Savings: decimal
}

CategoryAmountDto {
    Category: string
    Amount: decimal
    Percentage: decimal     // Of total
}
```

### 14.5 Dashboard Endpoint Updates

Extend the existing `/api/v1/dashboard/summary` to include payment data:

```
DashboardSummaryDto (Phase 3 additions) {
    // Existing Phase 2 fields...

    // New Phase 3 fields:
    LastPaymentDate: DateTime?
    LastPaymentAmount: decimal?
    TotalPaidThisMonth: decimal?
    AutoDebitActive: bool
    NextAutoDebitDate: DateOnly?
    HasFinancialStatement: bool
    FinancialStatementId: Guid?
}
```

### 14.6 Notification Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| `GET` | `/api/v1/notifications` | User | List user notifications (in-app) |
| `GET` | `/api/v1/notifications/unread-count` | User | Count of unread notifications |

```
NotificationDto {
    Id: Guid
    Type: NotificationType
    Subject: string?
    Body: string         // Plain text version for in-app display
    Status: NotificationStatus
    SentAt: DateTime?
    CreatedAtUtc: DateTime
    RelatedEntityType: string?
    RelatedEntityId: Guid?
}
```

---

## 15. API Layer — Error Handling & Edge Cases

### 15.1 Payment-Specific Error Responses

All errors follow the existing `ApiResponse<T>` pattern:

| Scenario | HTTP Status | Error Message |
|---|---|---|
| Loan not found | 404 | "Loan not found" |
| EMI not found | 404 | "EMI not found" |
| Loan not Active | 422 | "Loan must be Active to make a payment" |
| EMI already Paid | 422 | "This EMI has already been paid" |
| EMI status not payable (Upcoming) | 422 | "This EMI is not yet due for payment" |
| Amount mismatch | 422 | "Payment amount ₹{provided} does not match expected ₹{expected}" |
| Payment already in progress for this EMI | 409 | "A payment is already in progress for this EMI. Please wait or try again later." |
| Invalid Razorpay signature (client verify) | 400 | "Payment verification failed — signature mismatch" |
| Invalid Razorpay signature (webhook) | 400 | (no body — just status code) |
| Razorpay order creation failed | 502 | "Payment gateway error. Please try again." |
| Disbursement already exists for loan | 409 | "Disbursement has already been initiated for this loan" |
| Invalid IFSC code (Razorpay rejected) | 422 | "Invalid IFSC code: {ifsc}" |
| Refund amount exceeds payment | 422 | "Refund amount ₹{amount} exceeds payment amount ₹{paymentAmount}" |
| Mandate already active for loan | 409 | "An auto-debit mandate is already active for this loan" |
| File too large | 413 | "File size exceeds 10 MB limit" |
| Unsupported file format | 415 | "Unsupported file format '{ext}'. Allowed: CSV, XLSX, XLS, PDF" |
| File parse failed | 422 | "Could not parse file: {reason}" |
| Transaction log not found | 404 | "Transaction log not found" |
| Financial statement not available | 404 | "Financial statement not yet generated for this upload" |
| Unknown transaction category | 422 | "Unknown category: '{category}'" |
| User does not own resource | 403 | "Access denied" |

### 15.2 Webhook Error Handling

The webhook endpoint has special error handling rules:

1. **Return 200 OK** for successfully processed events (including idempotent skips)
2. **Return 200 OK** for unknown order IDs (could be a different Razorpay account's event)
3. **Return 400 Bad Request** ONLY for invalid signatures — this tells Razorpay not to retry (Razorpay will not retry 4xx errors)
4. **Return 5xx** for transient processing failures (DB outage, transaction failure, timeout) — Razorpay retries 5xx responses (up to 5 times with exponential backoff), so the payment will be re-delivered once the system recovers. Returning 200 on a failure would permanently lose the event.
5. **Response body** is ignored by Razorpay — do not include sensitive data

### 15.3 Razorpay Checkout JS Error Handling (Client-Side)

The Blazor UI must handle these Razorpay Checkout JS callback scenarios:

| Callback | Scenario | UI Action |
|---|---|---|
| `handler(response)` | Payment successful | Call `/verify` endpoint, show success page |
| `modal.ondismiss()` | User closed checkout popup | Show "Payment cancelled" message, allow retry |
| `handler` not called, page refreshes | Browser crash during checkout | Show payment history with "Processing" status. Background job will clean up. |
| `handler` called with error | Razorpay returned error | Show error message from Razorpay, allow retry |

### 15.4 Idempotency for Client Retries

If the user clicks "Pay" twice quickly:

1. **First click:** CreatePaymentOrder succeeds → order created
2. **Second click:** CreatePaymentOrder finds existing Initiated/Processing payment for same EMI → returns 409

The client should disable the "Pay" button after first click and show a loading spinner.

### 15.5 Concurrency Conflict Handling

Same pattern as Phase 2 — catch `DbUpdateConcurrencyException` globally:

```csharp
catch (DbUpdateConcurrencyException)
{
    return Conflict(ApiResponse<object>.Fail(
        "This record has been modified. Please refresh and try again."));
}
```

### 15.6 Rate Limiting

| Endpoint | Limit | Window |
|---|---|---|
| `POST /payments/create-order` | 5 per EMI per hour | Fixed window |
| `POST /payments/webhook` | 100 per minute (per IP) | Fixed window |
| `POST /analytics/upload` | 10 per user per hour | Fixed window |
| `PUT /analytics/transactions/{id}/category` | 60 per user per minute | Fixed window |

Use ASP.NET Core's built-in `AddRateLimiter()` with fixed window policies.

---

## 16. Admin API — Endpoints & Workflows

All admin endpoints go in `VelocityCredit.AdminApi`.

### 16.1 Payment Management Endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/v1/admin/payments` | List all payments with filters |
| `GET` | `/api/v1/admin/payments/{id}` | Full payment detail (includes Razorpay IDs for support) |
| `POST` | `/api/v1/admin/payments/{id}/refund` | Initiate refund |
| `POST` | `/api/v1/admin/payments/{id}/reconcile` | Manual reconciliation update |

**Admin Payment Listing:**

```
GET /api/v1/admin/payments?status=Captured&loanId={guid}&borrowerId={guid}&dateFrom=2026-01-01&dateTo=2026-04-12&sortBy=capturedAt&sortDirection=desc&page=1&pageSize=20

AdminPaymentDto {
    Id: Guid
    PaymentNumber: string
    Amount: decimal
    Status: PaymentStatus
    PaymentType: PaymentType
    PaymentMethod: string?
    RazorpayOrderId: string?
    RazorpayPaymentId: string?
    ReconciliationStatus: ReconciliationStatus
    LoanNumber: string
    BorrowerName: string
    BorrowerId: Guid
    CapturedAt: DateTime?
    CreatedAtUtc: DateTime
}
```

**Refund Request:**

```
POST /api/v1/admin/payments/{id}/refund
Body: {
    "amount": 5000.00,       // Optional — full refund if omitted
    "reason": "Customer requested refund — duplicate payment"
}

Response: PaymentDetailDto (with refund fields populated)
```

**Reconciliation Update:**

```
POST /api/v1/admin/payments/{id}/reconcile
Body: {
    "status": "Matched",       // Matched, Unmatched, ManuallyVerified
    "notes": "Verified against Razorpay settlement report"
}

Response: PaymentDetailDto
```

### 16.2 Disbursement Management Endpoints

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/v1/admin/loans/{loanId}/disburse` | Initiate loan disbursement |
| `GET` | `/api/v1/admin/disbursements` | List all disbursements with filters |
| `GET` | `/api/v1/admin/disbursements/{id}` | Disbursement detail |
| `POST` | `/api/v1/admin/disbursements/{id}/retry` | Retry a failed disbursement |

**Disbursement Request:**

```
POST /api/v1/admin/loans/{loanId}/disburse
Body: {
    "beneficiaryName": "Chethan D V G",
    "beneficiaryAccountNumber": "1234567890",
    "beneficiaryIfsc": "HDFC0001234"
}

Response: DisbursementTransferDto
```

**Disbursement Retry:**

```
POST /api/v1/admin/disbursements/{id}/retry

Precondition: DisbursementTransfer.Status == Failed
Action: Resets status to Initiated, retriggers transfer
Response: DisbursementTransferDto
```

### 16.3 Analytics Admin Endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/v1/admin/borrowers/{borrowerId}/financial-statements` | Get borrower's financial statements for credit assessment |
| `GET` | `/api/v1/admin/analytics/logs/{logId}/statement` | Get specific financial statement (admin view) |

These endpoints allow admin/credit officers to view a borrower's financial analysis during loan application review.

### 16.4 Notification Admin Endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/v1/admin/notifications` | List all notifications with filters |
| `GET` | `/api/v1/admin/notifications/stats` | Notification delivery stats (sent/failed/queued counts) |
| `POST` | `/api/v1/admin/notifications/{id}/retry` | Retry a failed notification |

### 16.5 Admin Dashboard Extensions

Extend existing admin dashboard stats endpoint:

```
GET /api/v1/admin/dashboard/stats

AdminDashboardStatsDto (Phase 3 additions) {
    // Existing Phase 2 fields...

    // New Phase 3 fields:
    TodayPaymentsCount: int
    TodayPaymentsTotal: decimal
    PendingDisbursementsCount: int
    OverdueLoansCount: int
    FailedPaymentsLast24h: int
    NotificationsQueuedCount: int
    NotificationsFailedCount: int
}
```

### 16.6 Admin Review Workflow (Phase 3 Additions)

When an admin reviews a loan application (Phase 2 flow), Phase 3 adds:

1. **Financial Analysis Tab:** If the borrower has uploaded bank statements, the admin review screen shows a "Financial Analysis" tab with:
   - Income summary, expense breakdown, savings rate
   - Income stability score
   - Recurring EMI obligations (detected from statement)
   - This data helps inform the approval/rejection decision

2. **Post-Approval Disbursement:** After approving an application and creating a loan:
   - Admin navigates to the loan detail → Disbursement section
   - Enters or confirms bank details (pre-filled from Borrower if available)
   - Clicks "Initiate Disbursement" → calls `InitiateDisbursementCommand`
   - Disbursement status updates in real-time (polling)

---

## 17. Frontend — Screens & UX Flows

### 17.1 Screen Inventory (13 New Screens)

| # | Screen | Route | Module | Priority |
|---|---|---|---|---|
| 1 | Pay EMI | `/my-loans/{loanId}/pay/{emiId}` | Payments | High |
| 2 | Payment Success | `/payments/success/{paymentId}` | Payments | High |
| 3 | Payment Failed | `/payments/failed/{paymentId}` | Payments | High |
| 4 | Payment History | `/payments/history` | Payments | High |
| 5 | Payment Receipt | `/payments/{paymentId}/receipt` | Payments | Medium |
| 6 | Auto-Debit Setup | `/my-loans/{loanId}/auto-debit` | Payments | Medium |
| 7 | Disbursement Status | `/my-loans/{loanId}/disbursement` | Payments | Medium |
| 8 | Upload Transaction Log | `/analytics/upload` | Analytics | High |
| 9 | Transaction Viewer | `/analytics/logs/{logId}/transactions` | Analytics | High |
| 10 | Smart Financial Statement | `/analytics/logs/{logId}/statement` | Analytics | High |
| 11 | Income Analysis | `/analytics/logs/{logId}/income` | Analytics | Medium |
| 12 | Expense Analysis | `/analytics/logs/{logId}/expenses` | Analytics | Medium |
| 13 | Savings Analysis | `/analytics/logs/{logId}/savings` | Analytics | Medium |

### 17.2 Pay EMI Screen

**Route:** `/my-loans/{loanId}/pay/{emiId}`

**Layout:**

```
┌─────────────────────────────────────────────┐
│ Pay EMI — Loan VCL-20260412-00015           │
├─────────────────────────────────────────────┤
│                                             │
│  EMI Details                                │
│  ┌─────────────────────────────────────┐    │
│  │ Installment #:  5 of 12            │    │
│  │ Due Date:       15 Apr 2026        │    │
│  │ EMI Amount:     ₹8,884.88         │    │
│  │ Late Fee:       ₹4.87            │    │
│  │ ──────────────────────────         │    │
│  │ Total Payable:  ₹8,889.75         │    │
│  └─────────────────────────────────────┘    │
│                                             │
│  ┌─────────────────────────────────────┐    │
│  │       [ Pay ₹8,889.75 ]            │    │
│  │       (Razorpay Checkout)           │    │
│  └─────────────────────────────────────┘    │
│                                             │
│  🔒 Payments secured by Razorpay            │
│                                             │
└─────────────────────────────────────────────┘
```

**Components Used:**
- `MudCard` for EMI details
- `MudButton` (Primary, Large) for Pay button
- `MudAlert` (Severity.Warning) if EMI is overdue — "This EMI is X days overdue. A late fee of ₹Y has been applied."
- `MudProgressCircular` — loading spinner while Razorpay order is created
- `MudOverlay` — shown while Razorpay Checkout popup is active

**Razorpay Checkout JS Integration:**

Since Blazor WebAssembly runs in the browser, use JavaScript interop to initialize Razorpay Checkout:

1. Add `razorpay-checkout.js` to `wwwroot/js/` in the Web project
2. Create a `RazorpayInterop.cs` service:

```csharp
public class RazorpayInterop
{
    private readonly IJSRuntime _js;

    public async Task<RazorpayCallbackResult> OpenCheckoutAsync(RazorpayCheckoutOptions options)
        => await _js.InvokeAsync<RazorpayCallbackResult>("razorpayInterop.openCheckout", options);
}
```

3. The JS interop function:
```javascript
window.razorpayInterop = {
    openCheckout: function(options) {
        return new Promise((resolve, reject) => {
            var rzp = new Razorpay({
                key: options.keyId,
                amount: options.amountInPaise,
                currency: options.currency,
                name: "Velocity Credit",
                description: `EMI Payment - ${options.loanNumber}`,
                order_id: options.orderId,
                prefill: {
                    name: options.borrowerName,
                    email: options.borrowerEmail,
                    contact: options.borrowerPhone
                },
                handler: function(response) {
                    resolve({
                        success: true,
                        razorpayPaymentId: response.razorpay_payment_id,
                        razorpayOrderId: response.razorpay_order_id,
                        razorpaySignature: response.razorpay_signature
                    });
                },
                modal: {
                    ondismiss: function() {
                        resolve({ success: false, cancelled: true });
                    }
                }
            });
            rzp.open();
        });
    }
};
```

**User Flow:**

1. User navigates to EMI payment page from Loan Detail → EMI Schedule → "Pay" button
2. Page loads EMI details (amount, due date, late fee)
3. User clicks "Pay ₹X" button
4. Button shows loading spinner → API call to `POST /payments/create-order`
5. On success → Razorpay Checkout popup opens (via JS interop)
6. User completes payment (card/UPI/netbanking)
7. Razorpay callback → Blazor receives response
8. API call to `POST /payments/verify` with Razorpay response data
9. On valid signature → redirect to Payment Success page
10. On dismiss (user closed popup) → show "Payment cancelled" message, enable retry
11. On error → redirect to Payment Failed page

**Corner Cases:**
- User has slow network and clicks Pay multiple times → disable button after first click, re-enable after 30 seconds if no response
- Razorpay Checkout JS fails to load (CDN down) → show fallback message "Payment gateway unavailable. Please try again later."
- Browser blocks popup → Razorpay Checkout JS is not a popup but an overlay, so this shouldn't happen. But test with strict popup blockers.

### 17.3 Payment Success Screen

**Route:** `/payments/success/{paymentId}`

**Layout:**
- Large green checkmark icon (`MudIcon` Checkmark)
- "Payment Successful!" heading
- Payment details: Amount, Date, Payment Method, Transaction ID (RazorpayPaymentId)
- "Download Receipt" button → navigates to `/payments/{paymentId}/receipt`
- "View Payment History" link
- "Back to Loan" link

**Note:** This page should be accessible even if the webhook hasn't processed yet. If Payment.Status is still Processing (webhook delayed), show: "Payment successful! Your EMI status will update shortly."

### 17.4 Payment Failed Screen

**Route:** `/payments/failed/{paymentId}`

**Layout:**
- Red X icon
- "Payment Failed" heading
- Failure reason (from Razorpay, user-friendly)
- "Try Again" button → navigates back to Pay EMI page
- "Contact Support" link

**Error Message Mapping (Razorpay → User-Friendly):**

| Razorpay Error | User Message |
|---|---|
| `BAD_REQUEST_ERROR: Payment processing cancelled by user` | "Payment was cancelled. You can try again." |
| `BAD_REQUEST_ERROR: Payment failed` | "Payment could not be processed. Please try a different payment method." |
| `GATEWAY_ERROR: Payment processing failed due to error at bank/wallet` | "Your bank declined the payment. Please contact your bank or try a different method." |
| `SERVER_ERROR` | "Payment gateway encountered an error. Please try again in a few minutes." |

### 17.5 Payment History Screen

**Route:** `/payments/history`

**Layout:**
- `MudDataGrid` with columns: Payment #, Amount, Status, Type, Method, Loan #, Date
- Status chips: `MudChip` color-coded (Green=Captured, Red=Failed, Yellow=Processing, Grey=Refunded)
- Filters: Status dropdown, Loan dropdown, Date range
- Click row → navigate to Payment Detail
- Each row has "Receipt" icon button for captured payments

**MudDataGrid Features:**
- Server-side pagination (`ServerData` binding)
- Sort by Date (default: descending), Amount
- Responsive: on mobile, hide Method and Loan columns

### 17.6 Payment Receipt Screen

**Route:** `/payments/{paymentId}/receipt`

**Layout:** Print-friendly receipt format

```
┌─────────────────────────────────────────────┐
│         VELOCITY CREDIT                      │
│         Payment Receipt                      │
├─────────────────────────────────────────────┤
│                                             │
│  Receipt No:   VCP-20260412-00001           │
│  Date:         12 Apr 2026, 14:30 IST       │
│                                             │
│  Borrower:     Chethan D V G                │
│  Loan No:      VCL-20260412-00015           │
│  EMI No:       5 of 12                      │
│                                             │
│  ─────────────────────────────────          │
│  Principal Component:  ₹8,200.00            │
│  Interest Component:   ₹684.88              │
│  Late Fee:             ₹4.87                │
│  ─────────────────────────────────          │
│  Total Paid:           ₹8,889.75            │
│  ─────────────────────────────────          │
│                                             │
│  Payment Method:  UPI (Google Pay)           │
│  Transaction ID:  pay_Abc123xyz             │
│  Status:          Captured ✓                │
│                                             │
│  [ 🖨 Print Receipt ]                       │
│                                             │
└─────────────────────────────────────────────┘
```

**Print functionality:** Use `MudButton` that calls `window.print()` via JS interop. Use `@media print` CSS to hide navigation, buttons, and show only the receipt card.

### 17.7 Auto-Debit Setup Screen

**Route:** `/my-loans/{loanId}/auto-debit`

**States:**

**State 1: No mandate exists**
- Information card explaining auto-debit (e-NACH mandate)
- Benefits: "Never miss an EMI payment", "No late fees"
- "Set Up Auto-Debit" button
- On click → API call → redirect to Razorpay authorization URL

**State 2: Mandate authenticated/active**
- Status badge: "Active ✓" (green)
- Details: Next debit date, Max amount, Bank account (last 4), Auth type
- "Cancel Auto-Debit" button with `MudDialog` confirmation

**State 3: Mandate cancelled/expired**
- Status badge: "Cancelled" / "Expired" (grey)
- "Set Up New Mandate" button (if loan is still Active)

**Corner Cases:**
- User returns from Razorpay auth page → page should poll mandate status or check on load
- Authorization URL expired → show error, provide "Try Again" button

### 17.8 Disbursement Status Screen

**Route:** `/my-loans/{loanId}/disbursement`

**Layout:**
- `MudTimeline` showing disbursement steps:
  1. ✅ Loan Approved — {date}
  2. ✅ Disbursement Initiated — {date}
  3. 🔄 Transfer Processing / ✅ Transfer Completed — {date}
  4. UTR Number: {utr} (if completed)
- Bank details (masked account number, IFSC, beneficiary name)
- Amount disbursed
- If Failed: show reason and "Contact Support" link

### 17.9 Upload Transaction Log Screen

**Route:** `/analytics/upload`

**Layout:**

```
┌─────────────────────────────────────────────┐
│ Upload Bank Statement                        │
├─────────────────────────────────────────────┤
│                                             │
│  ┌─────────────────────────────────────┐    │
│  │  📁 Drag & Drop your bank statement │    │
│  │     or click to browse              │    │
│  │                                     │    │
│  │  Supported: CSV, XLSX, XLS, PDF     │    │
│  │  Max size: 10 MB                    │    │
│  └─────────────────────────────────────┘    │
│                                             │
│  Bank Name (optional): [ HDFC Bank  ▾ ]     │
│                                             │
│  [ Upload & Analyse ]                       │
│                                             │
│  ─────────────────────────────────────      │
│                                             │
│  Previous Uploads:                          │
│  ┌──────────────────────────────────────┐   │
│  │ statement_jan.csv │ 450 txns │ Parsed│   │
│  │ statement_feb.xlsx│ 380 txns │ Parsed│   │
│  │ salary_slip.pdf   │ 0 txns  │ Failed│   │
│  └──────────────────────────────────────┘   │
│                                             │
└─────────────────────────────────────────────┘
```

**Components:**
- `MudFileUpload` with drag-and-drop, single file, accept=".csv,.xlsx,.xls,.pdf"
- `MudSelect` for bank name (optional — helps parser select correct format)
- `MudButton` (Primary) — "Upload & Analyse"
- `MudProgressLinear` — upload progress bar
- `MudTable` — previous uploads list with status badges
- `MudChip` — ParseStatus badges (Green=Parsed, Yellow=PartiallyParsed, Red=Failed)

**Upload Flow:**
1. User selects file (drag-and-drop or browse)
2. Client-side validation: file size, extension
3. User optionally selects bank name
4. Click "Upload & Analyse" → `POST /analytics/upload` (multipart)
5. Show progress bar during upload
6. On response: show parse result summary
7. If Parsed/PartiallyParsed → "View Transactions" and "View Financial Statement" buttons appear
8. If Failed → show error message, "Try Again" button

**Sample File Download:** Provide a link to download a sample CSV format file so users know the expected format.

**Corner Cases:**
- User uploads non-bank-statement CSV → parser will try, likely fail or produce garbage categories. Show PartiallyParsed with errors.
- PDF is scanned image → PdfPig extracts no text → return "PDF appears to be scanned. Please upload a digital PDF."

### 17.10 Transaction Viewer Screen

**Route:** `/analytics/logs/{logId}/transactions`

**Layout:**
- `MudDataGrid` with columns: Date, Description, Amount, Type (Credit/Debit), Category, Recurring
- Amount column: Green for Credit, Red for Debit
- Category column: clickable to edit — opens inline `MudSelect` dropdown
- Recurring column: `MudChip` "Monthly" / "Weekly" badge if recurring
- Filters bar: Category dropdown (multi-select), Type (Credit/Debit/All), Date range
- Export button: CSV download of visible data

**Category Edit Flow:**
1. User clicks category chip on a transaction
2. Inline dropdown appears with all category options
3. User selects new category
4. API call to `PUT /analytics/transactions/{id}/category`
5. Category updates, financial statement regenerates
6. Show `MudSnackbar` confirmation: "Category updated. Financial statement refreshed."

### 17.11 Smart Financial Statement Screen

**Route:** `/analytics/logs/{logId}/statement`

**Layout:**

```
┌─────────────────────────────────────────────────────┐
│ Financial Statement — Jan 2026 to Mar 2026          │
├─────────────────────────────────────────────────────┤
│                                                     │
│  Overview Cards (MudGrid — 4 columns)               │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌────────┐ │
│  │ Income   │ │ Expenses │ │ Savings  │ │ Rate   │ │
│  │ ₹1,50,000│ │ ₹1,05,000│ │ ₹45,000  │ │ 30%    │ │
│  └──────────┘ └──────────┘ └──────────┘ └────────┘ │
│                                                     │
│  Income Breakdown          Expense Breakdown        │
│  ┌────────────────┐       ┌─────────────────┐      │
│  │ 🥧 Pie Chart   │       │ 📊 Bar Chart    │      │
│  │ Salary: 85%    │       │ Rent: ₹25,000   │      │
│  │ Freelance: 12% │       │ EMI: ₹15,000    │      │
│  │ Interest: 3%   │       │ Groceries: ₹8k  │      │
│  └────────────────┘       └─────────────────┘      │
│                                                     │
│  Monthly Trends (Line Chart)                        │
│  ┌─────────────────────────────────────────────┐    │
│  │  📈                                         │    │
│  │  Income ━━━ Expense ━━━ Savings ━━━         │    │
│  │  Jan: 50k/35k  Feb: 50k/38k  Mar: 50k/32k │    │
│  └─────────────────────────────────────────────┘    │
│                                                     │
│  Income Stability: ████████░░ 82 (Stable)           │
│                                                     │
│  Recurring Expenses: ₹40,000/month                  │
│  Top: Rent ₹25,000 | EMI ₹15,000                   │
│                                                     │
│  [ View Detailed Income ] [ View Detailed Expenses ]│
│  [ View Savings Analysis ] [ View Transactions ]    │
│                                                     │
└─────────────────────────────────────────────────────┘
```

**Components:**
- `MudGrid` with `MudPaper` cards for overview stats
- MudBlazor Charts: `MudChart` (Pie) for income breakdown, `MudChart` (Bar) for expense breakdown
- `MudChart` (Line) for monthly trends
- `MudProgressLinear` with label for Income Stability Score
- `MudChip` for category labels
- Navigation buttons to detail analysis pages

**Chart Library:** MudBlazor includes basic chart components (`MudChart`). For more advanced charts (if needed), consider ApexCharts.Blazor or Blazor-ApexCharts (MIT license).

### 17.12 Income Analysis Screen

**Route:** `/analytics/logs/{logId}/income`

**Layout:**
- **Total Income:** Large display with monthly average
- **Income Stability Score:** Visual gauge with interpretation text
- **Sources Breakdown:** `MudChart` (Donut) — Salary, Freelance, Interest, Refunds, Other
- **Monthly Income Trend:** `MudChart` (Line) — income per month
- **Source Details Table:** `MudDataGrid` — Source name, Total amount, % of income, Recurring?
- **Insights:** Auto-generated text based on data:
  - "Your primary income source is Salary (85% of total income)"
  - "Income has been stable over the period (stability score: 82/100)"
  - "Freelance income detected — ₹30,000 total from 4 transactions"

### 17.13 Expense Analysis Screen

**Route:** `/analytics/logs/{logId}/expenses`

**Layout:**
- **Total Expenses:** Large display with monthly average
- **Category Breakdown:** `MudChart` (HorizontalBar) — top 10 categories
- **Monthly Expense Trend:** `MudChart` (Line) — expense per month
- **Month-over-Month Comparison:** Table showing increase/decrease per category
- **Recurring Expenses:** Highlighted section showing detected recurring debits
- **Category Details Table:** `MudDataGrid` — Category, Total, Monthly Avg, Transaction Count, % of total
- **Insights:**
  - "Your largest expense category is Rent (24% of total)"
  - "EMI obligations total ₹15,000/month"
  - "Grocery spending increased 15% month-over-month"

### 17.14 Savings Analysis Screen

**Route:** `/analytics/logs/{logId}/savings`

**Layout:**
- **Savings Rate:** Large percentage with color coding
  - Green (>30%): "Excellent savings rate"
  - Yellow (15-30%): "Good savings rate"
  - Orange (5-15%): "Below average savings rate"
  - Red (<5%): "Low savings rate — consider reducing discretionary spending"
- **Monthly Savings Trend:** `MudChart` (Area) — savings per month
- **Income vs Expense Comparison:** `MudChart` (StackedBar) — side by side per month
- **Savings Tips:** Contextual tips based on expense categories:
  - If Entertainment > 10%: "Consider reducing entertainment spending"
  - If Eating Out > 15%: "Cooking at home could save ₹X/month"
  - General: "Setting up an auto-transfer to savings on salary day helps maintain discipline"

### 17.15 Dashboard Home Updates

Extend the existing Dashboard (Phase 2) with Phase 3 widgets:

**New Dashboard Cards:**
- **Recent Payments Card:** Last 3 payments with status
- **Auto-Debit Status:** Active/Inactive badge with next debit date
- **Financial Health Card:** If financial statement exists — savings rate, income stability gauge
- **Quick Actions Update:** Add "Upload Statement", "View Payments" buttons

### 17.16 Navigation Updates

Add to the sidebar navigation (`NavMenu.razor`):

```
📊 Analytics
    ├── Upload Statement
    ├── My Statements
    └── (linked to specific statement pages)

💳 Payments
    ├── Payment History
    └── (Pay EMI accessed from Loan Detail)
```

### 17.17 MudBlazor Component Summary

| Component | Usage in Phase 3 |
|---|---|
| `MudDataGrid` | Transaction viewer, payment history |
| `MudChart` (Pie/Donut) | Income breakdown |
| `MudChart` (Bar/HorizontalBar) | Expense breakdown |
| `MudChart` (Line/Area) | Monthly trends, savings trends |
| `MudFileUpload` | Bank statement upload |
| `MudProgressLinear` | Upload progress, stability score |
| `MudTimeline` | Disbursement steps |
| `MudChip` | Status badges, category labels |
| `MudCard` / `MudPaper` | EMI details, overview stats |
| `MudButton` | Pay, Upload, actions |
| `MudAlert` | Overdue warnings, parse errors |
| `MudDialog` | Auto-debit cancellation confirmation |
| `MudSnackbar` | Category update confirmation |
| `MudOverlay` + `MudProgressCircular` | Checkout loading state |
| `MudSelect` | Bank name dropdown, category override |
| `MudBreadcrumbs` | Navigation trail in analysis pages |
| `MudTabs` | Statement sub-pages (Overview/Income/Expense/Savings) |

---

*Continue to [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) for security, testing, performance, implementation order, recommendations, and glossary.*
