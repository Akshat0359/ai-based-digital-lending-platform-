# Razorpay Money Flow — End-to-End Documentation & Gap Analysis

> **Audience:** Engineering, Product, Operations, and Compliance.
> **Scope:** Every place where Velocity Credit moves money through Razorpay — from approving a loan to receiving repayments — plus the gaps that still need to be closed before the platform is production-ready on the payments side.
> **Source-of-truth code paths:** `src/VelocityCredit.Infrastructure/Services/RazorpayService.cs`, `src/VelocityCredit.Application/Payments/**`, `src/VelocityCredit.Api/Controllers/PaymentsController.cs`, `src/VelocityCredit.AdminApi/Controllers/AdminDisbursementsController.cs`, `src/VelocityCredit.AdminApi/Controllers/AdminPaymentsController.cs`, `src/VelocityCredit.AdminApi/Controllers/AdminReconciliationController.cs`, `src/VelocityCredit.Infrastructure/Jobs/DisbursementPollingJob.cs`, `src/VelocityCredit.Ui/Pages/PayEmi.*`, `src/VelocityCredit.Ui/Pages/AutoDebitSetup.*`, `src/VelocityCredit.Ui/Pages/DisbursementStatus.*`.
>
> **Closure status:** the remediation plan lives in [`docs/PhasePlans/RazorpayCompletion/`](PhasePlans/RazorpayCompletion/). Phase 01 (domain model — entities, enums, value objects, state machines that close the modelling-side of every gap below) is ✅ landed; Phase 02–04 (persistence, services, jobs, APIs, frontend) are tracked there.

---

## 1. The Big Picture

Velocity Credit uses Razorpay for **three distinct money rails** in the loan lifecycle:

| # | Rail | Direction | Razorpay Product Used | Triggered By |
|---|------|-----------|-----------------------|--------------|
| 1 | **Loan Disbursement** | Velocity → Borrower bank A/C | **Razorpay Routes / Payouts** (Transfers API) | Admin clicks "Disburse" after approval |
| 2 | **EMI / Foreclosure Payment** | Borrower → Velocity | **Razorpay Orders + Checkout** (UPI / Card / Netbanking / Wallet) | Borrower from `My Loans → Pay EMI` |
| 3 | **Auto-Debit / E-Mandate** | Borrower → Velocity (recurring) | **Razorpay Subscriptions** (UPI Autopay / NACH e-mandate) | Borrower from `Auto-Debit Setup` |

Two operational rails sit on top of the above for admin visibility:

| # | Rail | Razorpay Product | Purpose |
|---|------|------------------|---------|
| 4 | **Reconciliation** | Razorpay **Settlements API** | Match what Razorpay paid us into our bank vs. what our DB says |
| 5 | **Refunds** | Razorpay Refunds API | Reverse a captured EMI / foreclosure payment |

The complete lifecycle is therefore:

```
Application → Approval → [1] Disburse to borrower → Loan goes Active
                                       │
                                       ▼
                              [3] Borrower sets up auto-debit (optional)
                                       │
                            ┌──────────┴──────────┐
                            ▼                     ▼
                   [2] Manual EMI payment   [3] Auto-debit charges monthly
                            │                     │
                            └──────────┬──────────┘
                                       ▼
                       Webhook updates Payment + EMI + Loan
                                       │
                                       ▼
                       [4] Daily reconciliation job
                                       │
                                       ▼
                       [5] Refunds (exception only)
```

---

## 2. Rail 1 — How the Borrower Receives Money (Disbursement)

### 2.1 Trigger
- A loan reaches `LoanStatus.PendingDisbursement` after KYC + approval.
- An **Administrator** opens the **Admin → Disbursements** screen and clicks *Disburse*, supplying the borrower's beneficiary `Name`, `Account Number`, and `IFSC`.

### 2.2 API Surface
| Method | Endpoint | Auth Policy |
|--------|----------|-------------|
| `POST` | `/api/v1/admin/loans/{loanId}/disburse` | `Disbursements.Initiate` (Administrator) |
| `GET`  | `/api/v1/admin/disbursements/by-loan/{loanId}` | `Disbursements.View` |
| `GET`  | `/api/v1/admin/disbursements/{id}` | `Disbursements.View` |
| `POST` | `/api/v1/admin/disbursements/{id}/retry` | `Disbursements.Retry` |
| `GET`  | `/api/v1/payments/disbursements/by-loan/{loanId}` (borrower-facing) | `Payments.ManageOwn` |

Controller: `AdminDisbursementsController` and `PaymentsController.GetDisbursementStatus`.

### 2.3 Domain & Persistence
- Entity: `Domain/Entities/Payments/DisbursementTransfer.cs`.
- States: `Initiated → Processing → Completed | Failed | Reversed` (the `DisbursementStatus` enum defines `Reversed = 4`; `DisbursementTransfer.MarkAsReversed(reason)` transitions `Completed → Reversed`).
- Failed transfers can be retried (see `IncrementRetry`, `MaxRetries`, `RetryCount`).
- `Reversed` is an exception state for investigation and reconciliation — it is **not** the normal "retry the failed payout" path. A reversed transfer should only be redone by initiating a new disbursement flow after the reversal has been confirmed and reviewed by ops.

### 2.4 Step-by-Step Flow (Code)

`InitiateDisbursementCommandHandler` (`src/VelocityCredit.Application/Payments/Handlers/InitiateDisbursementCommandHandler.cs`):

1. Verify the loan is in `PendingDisbursement`.
2. If a `DisbursementTransfer` already exists and is `Processing` / `Completed`, return it (idempotent).
3. If a previous transfer is `Failed`, reuse the row and call `IncrementRetry()`.
4. Call **`IRazorpayService.CreateTransferAsync(account, ifsc, name, amount, referenceId: "VCD-{loanId}")`**, which `POST`s to `https://api.razorpay.com/v1/transfers` (see `RazorpayService.cs`).
5. On success → `transfer.MarkAsProcessing(razorpayTransferId)` and **transition the loan to `Active`** via `loan.MarkDisbursed(...)`.
6. On exception → `transfer.MarkAsFailed(reason)` and surface the Razorpay error to the admin.

### 2.5 Status Settles via Polling (Not Webhook)

`Infrastructure/Jobs/DisbursementPollingJob.cs` runs on a `PeriodicTimer` (configurable via `DisbursementPolling.IntervalMinutes`):

- Loads all transfers in non-terminal states.
- Calls `IRazorpayService.GetTransferDetailAsync(razorpayTransferId)`.
- If Razorpay reports `status == "processed"` with a `utr` and `processed_at`, it calls `transfer.MarkAsCompleted(utr, completedAt)` (Razorpay's `processed_at` Unix timestamp is mapped to the domain `CompletedAt` field by `RazorpayService.GetTransferDetailAsync`).
- If a `failure_reason` is present, it calls `transfer.MarkAsFailed(reason)`.

**Why polling and not webhook?** See §6.2 (gap). The product currently does not subscribe to Razorpay's `transfer.processed` / `transfer.failed` / `transfer.reversed` webhook events.

### 2.6 What the Borrower Sees
- Page: `src/VelocityCredit.Ui/Pages/DisbursementStatus.razor` (Route: `/my-loans/{LoanId}/disbursement`).
- A timeline UI shows: *Initiated → Processing → Completed* with the **UTR** number, beneficiary masked account, and timestamps.
- Money lands in the borrower's bank account when the partner bank rail (IMPS / NEFT / RTGS, decided by Razorpay Routes) settles, normally in seconds for IMPS and within the next batch for NEFT.

### 2.7 Funding Source
The Razorpay merchant account must have a **funded balance** (or a linked Routes/Payouts balance) sufficient to cover `loan.DisbursedAmount`. Velocity Credit therefore needs to top up Razorpay either via:
- Direct virtual-account funding, or
- Linking an RBL/ICICI Current Account Payouts source (RazorpayX).

**This funding mechanism is not modelled in code today** — see §6.7.

---

## 3. Rail 2 — How the Borrower Pays Back (Manual EMI / Foreclosure)

### 3.1 Trigger & UI
- Borrower navigates to `My Loans → {Loan} → Pay EMI` (`src/VelocityCredit.Ui/Pages/PayEmi.razor`).
- For foreclosure: a separate "Foreclose Loan" CTA on the loan detail page.

### 3.2 API Surface (Borrower)
| Method | Endpoint | Purpose |
|--------|----------|---------|
| `POST` | `/api/v1/payments/create-order` | Create a Razorpay order for a single EMI |
| `POST` | `/api/v1/payments/verify` | Server-side verify after Checkout success |
| `POST` | `/api/v1/payments/foreclosure/create-order` | Foreclosure order |
| `POST` | `/api/v1/payments/foreclosure/complete` | Complete foreclosure after Checkout |
| `POST` | `/api/v1/payments/webhook` | **Anonymous** Razorpay webhook receiver |
| `GET`  | `/api/v1/payments/history` | Paginated payment history |
| `GET`  | `/api/v1/payments/{id}` | Payment detail |
| `GET`  | `/api/v1/payments/{id}/receipt` | Receipt-shaped DTO for PDF |

### 3.3 The Three-Phase Pay-Back Flow

#### Phase A — Create order (server)
`CreatePaymentOrderCommandHandler`:
1. Validate loan ownership, loan status (`Active`), and EMI status (not already `Paid`/`Waived`).
2. Validate amount is within `EMI total + late fee + ₹1` tolerance.
3. **Idempotency:** lookup `Payment` by `Receipt = IdempotencyKey`. If a non-failed payment exists, return its order; if a `Failed` payment exists, reset via `Payment.PrepareRetry()` and reuse the row to avoid violating the `IX_Payments_Receipt` unique index.
4. Call **`IRazorpayService.CreateOrderAsync(amount, receipt, "INR", notes)`** (`POST /v1/orders`).
5. Persist `Payment` in `Processing` state with `RazorpayOrderId`, plus a `PaymentStatusHistory` row for audit.
6. Return `PaymentOrderDto { PaymentId, RazorpayOrderId, Amount, KeyId, ... }`.

#### Phase B — Open Razorpay Checkout (browser)
`src/VelocityCredit.Web/wwwroot/js/razorpay-checkout.js` + `src/VelocityCredit.Ui/Services/RazorpayInterop.cs`:
- Loads Razorpay Checkout SDK with the `keyId`, `amountInPaise`, `order_id`, and prefill data.
- Borrower picks UPI / Card / Netbanking / Wallet — Razorpay handles 2FA/3DS/UPI PIN.
- `handler` callback yields `{ razorpay_payment_id, razorpay_order_id, razorpay_signature }`.
- Cancellation/failure are surfaced as `success: false` + `cancelled` or `error`.

#### Phase C — Server-side verification
`VerifyPaymentCommandHandler` (called via `/payments/verify`):
1. Compute HMAC-SHA256 of `"{order_id}|{payment_id}"` using `KeySecret` (`RazorpayService.VerifyPaymentSignature`, constant-time compare).
2. If valid → `payment.MarkAsCaptured(...)`, mark EMI paid, update outstanding via `Loan.UpdateOutstandingAfterPayment(principal, interest)`, close loan if last EMI.
3. If signature is invalid → return failure; the payment row remains `Processing` and will eventually be reconciled to `Captured` or `Failed` by the webhook.

#### Phase D — Webhook (defence-in-depth)
`POST /api/v1/payments/webhook` is **AllowAnonymous** but signed. `ProcessWebhookCommandHandler`:
- Verifies `X-Razorpay-Signature` against `WebhookSecret` (HMAC-SHA256, constant-time compare).
- Currently reacts to **only three event types**:
  - `payment.captured` → idempotent capture, dedupe by `RazorpayPaymentId`, marks EMI paid, updates loan outstanding, closes loan if last EMI.
  - `payment.authorized` → logged, no-op (waits for `payment.captured`).
  - `payment.failed` → marks payment `Failed`.
- Every other event is acknowledged with `200 OK` but **silently ignored** (subscription, refund, transfer, settlement, dispute…). This is the single biggest behavioural gap — see §6.1.

### 3.4 Foreclosure
- `CreateForeclosureOrderCommand` → builds an order for `principalOutstanding + accruedInterest + foreclosureCharges` (handler computes the breakdown).
- `CompleteForeclosurePaymentCommand` runs after Checkout to (a) verify the signature, (b) mark all unpaid EMIs paid, and (c) transition the loan to `Closed`.

### 3.5 Receipts & History
- `PaymentReceipt.razor` renders the captured payment via `GetPaymentReceiptQuery`.
- `PaymentHistory.razor` lists payments via `GetPaymentHistoryQuery` (supports `loanId` and `status` filters).

---

## 4. Rail 3 — Auto-Debit / E-Mandate (Recurring)

### 4.1 Borrower Flow
- Page: `src/VelocityCredit.Ui/Pages/AutoDebitSetup.razor`.
- Borrower clicks *Set up auto-debit* on an `Active` loan.
- Browser navigates to Razorpay's `short_url`, where the borrower authenticates the e-mandate (UPI Autopay PIN or NACH netbanking).

### 4.2 Server Flow — `SetupAutoDebitCommandHandler`
1. Read `Razorpay:DefaultSubscriptionPlanId`. If empty → fail with descriptive error.
2. Verify loan ownership and `Active` status.
3. Detect any existing in-flight mandate (`Created` / `Authenticated` / `Active`) and short-circuit (or reject) to prevent duplicate Razorpay subscriptions.
4. Call **`IRazorpayService.CreateCustomerAsync(name, email, phone)`** if no `RazorpayCustomerId` yet.
5. Call **`IRazorpayService.CreateSubscriptionAsync(planId, customerId, totalCount = remainingEmis)`** (`POST /v1/subscriptions`).
6. Persist `AutoDebitMandate { Status = Created, RazorpaySubscriptionId, RazorpayCustomerId, MaxAmount = EmiAmount * 1.5 }`.
7. Return `{ SubscriptionId, AuthorizationUrl }` to the UI.

### 4.3 Cancellation
- `DELETE /api/v1/payments/auto-debit/{mandateId}` → `CancelAutoDebitCommandHandler` calls `IRazorpayService.CancelSubscriptionAsync(...)` and transitions the mandate to `Cancelled`.

### 4.4 Domain States (`AutoDebitMandate.cs`)
`Created → Authenticated → Active → (Paused) → Cancelled | Expired`.

### 4.5 ⚠️ Missing Pieces
- The mandate-lifecycle transitions are wired by the domain methods `Authenticate(...)`, `Activate(activatedAt, nextDebitDate)`, `Pause()`, `Resume(nextDebitDate)`, `Cancel(reason, cancelledAt)`, and `Expire()` (defined in `AutoDebitMandate.cs`). Outside of unit tests these methods are **never invoked anywhere in the application**. They are only meant to be driven by the `subscription.authenticated` / `subscription.activated` / `subscription.charged` / `subscription.halted` / `subscription.cancelled` Razorpay webhooks, **which the webhook handler does not listen for** (§6.1). Net effect today: every mandate stays in `Created` forever, no auto-debit is recorded against any EMI, and the loan never gets credited from a recurring charge.
- See §6.3 for the full list.

---

## 5. Rail 4 & 5 — Admin Tracking, Reconciliation, Refunds

### 5.1 Admin Screens (Blazor — `src/VelocityCredit.AdminUi/Pages`)

| Screen | Razor Page | Powered By |
|--------|-----------|-----------|
| Disbursement queue / detail | `AdminDisbursements.razor` | `AdminDisbursementsController` |
| Payments search & detail | (via `AdminPaymentsController`) | `GET /admin/payments` (paginated) |
| Refund initiation | (via `AdminPaymentsController`) | `POST /admin/payments/{id}/refund` |
| Reconciliation | `AdminReconciliation.razor` | `AdminReconciliationController` |
| Dashboard KPIs | `AdminDashboard.razor` | `AdminDashboardController` (totals from `DashboardAggregationService`) |
| Audit log | `AdminAuditLog.razor` | `AdminAuditLogController` |

### 5.2 Admin Payment Tracking (`AdminPaymentsController`)
| Method | Endpoint | Policy |
|--------|----------|--------|
| `GET` | `/api/v1/admin/payments` (paged, filter by status / loan / borrower) | `Payments.View` |
| `GET` | `/api/v1/admin/payments/{id}` | `Payments.View` |
| `POST` | `/api/v1/admin/payments/{id}/refund` | `Payments.Refund` |
| `POST` | `/api/v1/admin/payments/{id}/reconcile` | `Payments.Reconcile` |

The `/refund` endpoint runs `InitiateRefundCommandHandler` which calls **`IRazorpayService.CreateRefundAsync(razorpayPaymentId, amount, reason)`** (`POST /v1/payments/{id}/refund`).

### 5.3 Reconciliation (`AdminReconciliationController` + `ReconciliationEngine`)
| Method | Endpoint | Policy |
|--------|----------|--------|
| `GET` | `/admin/reconciliation/reports` | `Reconciliation.View` |
| `GET` | `/admin/reconciliation/reports/{id}` | `Reconciliation.View` |
| `POST` | `/admin/reconciliation/reports/run` | `Reconciliation.Run` |
| `POST` | `/admin/reconciliation/reports/{id}/items/{itemId}/resolve` | `Reconciliation.Resolve` |
| `GET` | `/admin/reconciliation/reports/{id}/export` | `Reconciliation.View` |
| `POST` | `/admin/reconciliation/reports/upload-settlement` | `Reconciliation.Run` |

The engine (`Infrastructure/Services/ReconciliationEngine.cs`) compares:
- Razorpay settlements for `[periodStart, periodEnd]` — pulled by `IRazorpaySettlementService.GetSettlementsAsync` or imported from CSV via `ImportFromCsvAsync`, **vs.**
- DB `Payment` rows in `Captured` state for the same period.

It produces a `ReconciliationReport` with `ReconciliationItem`s per discrepancy (Matched / OnlyInBank / OnlyInDb / AmountMismatch). Items can be manually resolved by an admin.

### 5.4 Background Jobs (`Infrastructure/Jobs`)
| Job | What it does |
|-----|--------------|
| `DisbursementPollingJob` | Polls Razorpay for `transfer` status until UTR returned (§2.5). |
| `ReconciliationJob` | Optionally schedules nightly `ReconciliationEngine.RunAsync` for the previous day. |
| `AdminAlertJob` | Surfaces failed-disbursement / failed-mandate / unmatched-reconciliation alerts to the admin dashboard. |

### 5.5 Telemetry & Health
- `Infrastructure/Telemetry/PaymentMetrics.cs` and `AdminMetrics.cs` emit OpenTelemetry counters / histograms (orders created, captures, failures, refunds).
- `Infrastructure/HealthChecks/RazorpayHealthCheck.cs` pings Razorpay's API to surface gateway downtime in `/health`.

---

## 6. Identified Gaps in the Razorpay Flow

These are the items that are **missing, stubbed, or only partially wired up**. Each one is real (verified in the source code referenced).

### 6.1 ❗ Webhook handler ignores most events
**Where:** `Application/Payments/Handlers/ProcessWebhookCommandHandler.cs` only switches on `payment.captured`, `payment.authorized`, `payment.failed`.
**Missing events:**
- `subscription.authenticated`, `subscription.activated`, `subscription.charged`, `subscription.halted`, `subscription.cancelled`, `subscription.completed`, `subscription.pending`, `subscription.paused`, `subscription.resumed` — break Rail 3.
- `refund.created`, `refund.processed`, `refund.failed` — admin refund stays in whatever state the synchronous API call returned.
- `transfer.processed`, `transfer.failed`, `transfer.reversed` — should drive Rail 1 instead of polling.
- `payment.dispute.created`, `payment.dispute.won`, `payment.dispute.lost` — chargebacks have no code path.
- `settlement.processed` — could feed reconciliation.
- `order.paid` — useful for cross-checking.
**Impact:** Auto-debit never works end-to-end; refunds are not eventually-consistent; chargebacks are invisible.

### 6.2 ❗ `RazorpaySettlementService` is a stub
**Where:** `Infrastructure/Services/RazorpaySettlementService.cs`.
**Symptoms:** Both `GetSettlementsAsync` and `ImportFromCsvAsync` log a warning and return an empty array. The class itself documents this: *"This stub causes every reconciliation run to compare against zero Razorpay records, producing misleading clean reports."*
**Impact:** The reconciliation report runs cleanly only because there is nothing to compare against. Production must implement the **Razorpay Settlements API** (`GET /v1/settlements`, `GET /v1/settlements/recon/combined`) and a working CSV importer for the daily settlement file Razorpay emails to the merchant.

### 6.3 ❗ E-Mandate state machine never advances past `Created`
**Where:** `Domain/Entities/Payments/AutoDebitMandate.cs` defines `Authenticate(...)`, `Activate(activatedAt, nextDebitDate)`, `Pause()`, `Resume(nextDebitDate)`, `Cancel(reason, cancelledAt)`, and `Expire()`. None of these are called outside unit tests.
**Cause:** Direct consequence of §6.1 — the webhooks that should drive these transitions are not handled.
**Impact:** No EMIs are ever auto-charged through Velocity's flow, even after the borrower successfully authorises the e-mandate on Razorpay's hosted page.

### 6.4 ❗ Auto-debit charges have no Payment row creation path
Even if §6.1/§6.3 were fixed, there is no handler that, on `subscription.charged`, **creates a `Payment` row, links it to the next unpaid EMI, marks the EMI paid, and updates the loan**. Today that flow only exists for the manual `payment.captured` path in `HandlePaymentSuccessAsync` — but that path keys off `RazorpayOrderId`, which subscription charges do not carry. A separate strategy is needed (e.g. key off `subscription_id` + `payment.id` and resolve the EMI from `AutoDebitMandate → Loan`).

### 6.5 ❗ No webhook event log / replay store
**Symptoms:** `ProcessWebhookCommandHandler` only deduplicates by walking the `Payments` table. There is no `WebhookEvent` table that stores `(razorpay_event_id, event_type, raw_body, received_at, processed_at, error)`.
**Impact:**
- No durable audit of what Razorpay sent.
- No replay capability when a handler bug is fixed.
- Razorpay's "redeliver" button has nothing to compare against, increasing the risk of double-processing if dedupe logic ever has a hole.
**Recommendation:** persist every webhook in a `WebhookEvents` table keyed on Razorpay's `id` field (event UUID), with a unique index, before any business logic runs.

### 6.6 ❗ Refund flow is fire-and-forget
`InitiateRefundCommandHandler` calls `CreateRefundAsync` and stores the result synchronously. There is no:
- Polling job for `pending` refunds.
- Webhook handler for `refund.processed` / `refund.failed`.
- State machine on `Payment.Refunded` covering partial vs. full refunds (the `Status` enum has only `Refunded`, no `PartiallyRefunded`).
**Impact:** Admins cannot trust that a refund actually settled; partial refunds are misrepresented.

### 6.7 ❗ Razorpay funding source not modelled
- `RazorpayService.CreateTransferAsync` assumes the merchant balance is sufficient to disburse. There is no balance pre-check, no low-balance alerting, and no record of inbound funding (top-ups from Velocity's bank into Razorpay).
- For RBI-compliant lending, the disbursement source-of-funds must be tracked. Today the Loan ledger only knows that *a transfer was initiated*, not *which Velocity bank account funded it*.

### 6.8 ⚠️ Polling-based disbursement is fragile
- `DisbursementPollingJob` rate-limits at 500 ms between calls. With many transfers, the loop can take longer than the timer interval.
- A failed Razorpay API call simply logs a warning; there is no exponential backoff or per-transfer retry counter dedicated to *poll* failures (separate from *transfer* failures).
- Replacing this with `transfer.*` webhook handling (see §6.1) would be both more reliable and lower latency.

### 6.9 ✅ ~~Idempotency key collisions across borrowers~~ — *not a gap*
On review, `CreatePaymentOrderCommand.IdempotencyKey` is **server-computed deterministically** as `vc-emi-{LoanId}-{EmiId}` (and `vc-foreclosure-{LoanId}` for foreclosure) inside the command record itself (`src/VelocityCredit.Application/Payments/Commands/PaymentCommands.cs`). The client never supplies the key, so the cross-borrower collision scenario originally listed here cannot occur. `IX_Payments_Receipt` plus the deterministic format already give us correct exactly-once semantics for one-time payments. **No remediation required.** Auto-debit charges (introduced in §6.3/§6.4) will be assigned their own server-side receipt format (e.g. `AD:{mandateId}:{installmentNumber}`) when the recurring-charge handler is built.

### 6.10 ⚠️ Webhook endpoint accepts any signed body without IP allow-listing
`/api/v1/payments/webhook` is `[AllowAnonymous]` and only enforces HMAC. Razorpay publishes a static IP allow-list; an additional middleware check would harden against secret leakage.

### 6.11 ⚠️ Currency hard-coded to INR
`CreatePaymentOrderCommandHandler` hard-codes `"INR"` and `RazorpayService.RupeesToPaise` assumes 2-decimal currency. Multi-currency support (NRI loans, FX) would need new code.

### 6.12 ⚠️ Borrower PII sent to Razorpay
`SetupAutoDebitCommandHandler` sends full borrower name + email + phone to `CreateCustomerAsync`. There is no consent flag or data-minimisation toggle, and no record in our DB of *which* PII fields were shared (relevant for DPDP Act compliance).

### 6.13 ⚠️ No dispute/chargeback entity
There is no `Dispute` entity nor any handling of `payment.dispute.*` webhooks. RBI lending guidelines require a dispute register.

### 6.14 ⚠️ No reconciliation between auto-debit charges and EMIs in DB
Even after §6.4 is implemented, there is no **dedicated** reconciliation lane that compares Razorpay subscription invoices vs. Velocity EMIs (only the generic settlements vs. payments lane, which lumps everything together).

### 6.15 ⚠️ Test/Live key isolation not encoded
`RazorpayOptions { KeyId, KeySecret, WebhookSecret, BaseUrl }` does not carry a `Mode = Test|Live` flag, so an operator who accidentally points production at `https://api.razorpay.com/v1/` with test keys will get 401s rather than a guarded refusal.

### 6.16 ℹ️ Disbursement uses a generic `referenceId = "VCD-{loanId}"`
This works, but Razorpay caps reference IDs at 40 chars and rejects duplicates across retries beyond a window. Consider including a retry suffix (`VCD-{loanId}-{attempt}`) so retried transfers don't clash with the originally-failed one.

### 6.17 ℹ️ `MaxAmount = EmiAmount * 1.5` is hard-coded
Auto-debit mandates are capped at 1.5× EMI. For loans with variable late-fee policies or SMA buckets this may be too tight. Make configurable per loan product.

---

## 7. Summary — Direct Answers to the Stated Questions

> **Q1. When the loan gets approved, how will the borrower receive money?**
The admin clicks *Disburse* in the Admin UI. The server creates a `DisbursementTransfer`, calls Razorpay Routes/Payouts (`POST /v1/transfers`) with the borrower's bank account, and transitions the loan to `Active`. A background polling job then watches the transfer until Razorpay returns a `processed` status with a UTR, at which point the borrower's bank account is credited. The borrower can track the timeline at `/my-loans/{loanId}/disbursement`.
**Gap:** funding source not modelled (§6.7); webhook-driven status would be better than polling (§6.8); transfer-level events ignored (§6.1).

> **Q2. How will the borrower pay back?**
Two paths. *(a)* **Manual EMI / foreclosure:** borrower opens Razorpay Checkout from `Pay EMI`, server creates an order via `POST /v1/orders`, Checkout handles UPI/Card/NB/Wallet, borrower returns with a payment ID + signature, server verifies HMAC and marks the EMI paid, and a redundant `payment.captured` webhook does the same idempotently. *(b)* **Auto-debit:** borrower authorises a Razorpay Subscription (UPI Autopay or NACH e-mandate); Razorpay then debits the borrower automatically every cycle.
**Gap:** the auto-debit path is only half-implemented — the recurring `subscription.*` webhooks are not handled, so no EMI is ever credited via auto-debit today (§6.1, §6.3, §6.4).

> **Q3. How is the admin tracking these?**
Through the Admin Blazor UI: *Disbursements*, *Payments*, *Reconciliation*, *Audit Log*, and *Dashboard* screens, each backed by a controller (`AdminDisbursementsController`, `AdminPaymentsController`, `AdminReconciliationController`, `AdminAuditLogController`, `AdminDashboardController`) and supplemented by background jobs (`DisbursementPollingJob`, `ReconciliationJob`, `AdminAlertJob`) and OTel metrics.
**Gap:** reconciliation is currently meaningless because `RazorpaySettlementService` is a stub (§6.2); refunds and chargebacks have no eventual-consistency loop (§6.6, §6.13); no per-event webhook log makes audit and replay difficult (§6.5).

---

## 8. Recommended Build Order to Close the Gaps

A pragmatic sequence — each step is independently shippable:

1. **Persistent webhook event log** (§6.5). Foundation for everything else.
2. **Real Razorpay Settlements integration** (§6.2). Makes reconciliation trustworthy.
3. **Subscription / auto-debit webhooks** (§6.1, §6.3, §6.4). Activates Rail 3 end-to-end.
4. **Transfer webhooks** replacing/augmenting the polling job (§6.1, §6.8).
5. **Refund webhooks + partial-refund state** (§6.1, §6.6).
6. **Dispute / chargeback entity + webhooks** (§6.13).
7. **Funding-source ledger** (§6.7) — needed before scale-up.
8. **Hardening:** IP allow-list (§6.10), Live/Test mode flag (§6.15), per-product mandate cap (§6.17), DPDP consent log (§6.12).

---

## 9. Quick Reference — Razorpay Endpoints Currently Called

| Razorpay API | Where |
|--------------|-------|
| `POST /v1/orders` | `RazorpayService.CreateOrderAsync` (EMI + foreclosure) |
| `POST /v1/transfers` | `RazorpayService.CreateTransferAsync` (disbursement) |
| `GET  /v1/transfers/{id}` | `RazorpayService.GetTransferDetailAsync` (polling job) |
| `POST /v1/customers` | `RazorpayService.CreateCustomerAsync` (auto-debit setup) |
| `POST /v1/subscriptions` | `RazorpayService.CreateSubscriptionAsync` (auto-debit setup) |
| `POST /v1/subscriptions/{id}/cancel` | `RazorpayService.CancelSubscriptionAsync` |
| `GET  /v1/payments/{id}` | `RazorpayService.GetPaymentDetailAsync` (admin detail) |
| `POST /v1/payments/{id}/refund` | `RazorpayService.CreateRefundAsync` (admin refund) |
| **`GET  /v1/settlements`** | **NOT CALLED** — stubbed (§6.2) |
| **Webhook events beyond 3** | **NOT HANDLED** (§6.1) |

---

> **Status — 2026-05-02:** all gaps in this document are closed in
> [`docs/PhasePlans/RazorpayCompletion/`](PhasePlans/RazorpayCompletion/)
> phases 01–04 (settlements + extended webhook handlers in 02; admin
> tooling, dispute lifecycle, and reconciliation UI in 03; logging
> redaction, body-size cap, dual-approval, distributed tracing, cached
> health check, admin rate-limiting in 04). Refer to
> [`04-CROSS_CUTTING_CONCERNS.md`](PhasePlans/RazorpayCompletion/04-CROSS_CUTTING_CONCERNS.md)
> for the consolidated implementation status footer.

---

*End of document.*
