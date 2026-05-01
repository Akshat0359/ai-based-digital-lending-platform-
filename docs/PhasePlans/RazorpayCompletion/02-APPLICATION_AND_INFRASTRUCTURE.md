# Razorpay Completion — Part 2 — Application & Infrastructure

> **Audience:** Developers implementing the Razorpay completion phase
> **Prerequisites:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) first
> **Companion documents:**
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)
>
> **Upstream status:** Phase 01 is ✅ landed — every domain entity (`WebhookEvent`, `Refund`, `Dispute`, `MerchantFundingLedger`), enum (`RazorpayMode`, `WebhookEventStatus`, `RefundStatus`, `DisputeStatus`, `FundingDirection`, `DisbursementSource`), value object (`RazorpayEventEnvelope`), and modified-entity method described in `01-OVERVIEW_AND_DOMAIN.md` is implemented and unit-tested. Phase 02 below picks up persistence, services, and orchestration.

This part walks through the **application** (CQRS) and **infrastructure** (services, jobs, EF, migrations) work for each of the eight workstreams (WS-1 … WS-8). Inside each workstream we describe **purpose → action steps → returns → error scenarios** in the same shape the existing Phase 6 docs use.

---

## 9. WS-1 — Razorpay Mode + Configuration Hardening

### 9.1 `IRazorpayService` Surface — No Behavioural Change

Existing methods stay identical. The following two are added:

| Method | Purpose |
|--------|---------|
| `Task<RazorpayBalanceSnapshot> GetMerchantBalanceAsync(CancellationToken)` | For WS-8 funding-source pre-check. Live calls `GET /v1/balance`; Mock returns a configurable in-memory amount. |
| `RazorpayMode Mode { get; }` | So upstream services can shape behaviour without re-injecting `IOptions`. |

### 9.2 `RazorpayService` Implementation

- Constructor reads `RazorpayOptions.Mode`. If `BaseUrl` is empty, derive: both Sandbox and Live use `https://api.razorpay.com/v1/` (Razorpay does not have separate hostnames; mode is a function of the keys).
- All `PostAsJsonAsync` / `GetAsync` calls already redact `Authorization` from logs via `HttpClient` filter; extend to redact request/response bodies in Live mode (sample only when `LogLevel = Debug`).
- Add Polly resilience pipeline registered against the named `HttpClient("Razorpay")`:
  - Sandbox: 3 retries, 200 ms→1 s exponential, no circuit breaker.
  - Live: 5 retries, 500 ms→8 s exponential, circuit breaker after 10 consecutive 5xx.

### 9.3 `MockRazorpayService`

- Lives in `VelocityCredit.Infrastructure/Services/Razorpay/Mock/MockRazorpayService.cs`.
- Backed by an in-memory dictionary plus a `Channel<RazorpayEventEnvelope>` that the test infrastructure can drain to simulate webhook delivery.
- Registered only when `RazorpayMode.Mock`.

### 9.4 `RazorpayOptionsValidator`

> **Purpose:** Fail-fast at startup when configuration is inconsistent with the declared `Mode`.
>
> **Action Steps:**
> 1. If `Mode = Live` and `KeyId` does not start with `rzp_live_` → fail.
> 2. If `Mode = Sandbox` and `KeyId` starts with `rzp_live_` → fail (operator likely set the wrong env-var bundle).
> 3. If `Mode = Live` and `WebhookIpAllowList.Length == 0` → fail.
> 4. If `Mode != Mock` and any of `KeyId`, `KeySecret`, `WebhookSecret` are empty → fail.
> 5. If `BaseUrl` is non-empty, validate it parses and uses HTTPS.
> 6. If `Reconciliation.AutoFetchSettlements = true` and `Mode = Mock` → warn (test-only setting).
>
> **Returns:** `ValidateOptionsResult.Success` or `Fail(string)`.

### 9.5 DependencyInjection Wiring

A single new method `AddRazorpayPlatform(this IServiceCollection, IConfiguration)` consolidates all Razorpay registrations. It chooses the right `IRazorpayService` based on `Mode` and registers the new `IRazorpaySettlementsApiClient`, `IWebhookDispatcher`, and `IWebhookEventRepository` (defined later in this document).

---

## 10. WS-2 — Webhook Event Log + Dispatcher

### 10.1 New Service: `IWebhookDispatcher`

> **Purpose:** Single entry point for inbound Razorpay webhooks. Verifies signature, persists the raw event, dispatches to the appropriate `IWebhookEventHandler<T>`, records outcome.
>
> **Why it exists:** Today `ProcessWebhookCommandHandler` mixes verification, parsing, and business logic. Splitting them isolates concerns and makes per-event-type handlers testable in isolation.

#### Action Steps
1. Receive `(rawBody, signature, sourceIp)` from the controller.
2. **IP allow-list check** (Live only): fail with 403 if not in `WebhookIpAllowList` (and the loopback / dev addresses).
3. **HMAC verify** via existing `IRazorpayService.VerifyWebhookSignature`.
4. **Idempotency**: parse the verified JSON body to extract its top-level `id` (Razorpay's event UUID — not a header). The `WebhookEvents.RazorpayEventId` column is backed by a unique index. On SQL Server, attempt the `INSERT` and catch `DbUpdateException` whose inner SQL error number is 2601/2627 (duplicate key) — treat it as "already recorded".
   - Duplicate ⇒ load the existing row, return 200, set status `Skipped (duplicate)`.
5. Resolve `IWebhookEventHandler<T>` from a keyed registry by `EventType`. Missing ⇒ status `Skipped (no handler)`, return 200.
6. Open a CQRS-style scope, call the handler. On success, set `Status = Processed`, populate `RelatedEntityType/Id`. On exception, set `Status = Failed`, persist truncated stack into `LastError`, return 200 (so Razorpay does not infinitely redeliver — admin can retry from Webhook Inbox).
7. Always commit the `WebhookEvent` row (in its own UoW transaction) before returning, so the audit log is always written.

### 10.2 `IWebhookEventHandler<TEnvelope>` Registry

```csharp
public interface IWebhookEventHandler
{
    string EventType { get; }   // e.g. "payment.captured"
    Task HandleAsync(WebhookEvent record, JsonElement payload, CancellationToken ct);
}
```

DI registers all handlers as `IEnumerable<IWebhookEventHandler>`; `WebhookDispatcher` builds an `IReadOnlyDictionary<string, IWebhookEventHandler>` once at startup. New event types only require adding a new handler class.

### 10.3 Webhook Handlers Introduced in this Phase

| EventType | Handler | Workstream |
|-----------|---------|-----------|
| `payment.captured` | `PaymentCapturedHandler` (refactor of existing logic) | WS-2 |
| `payment.authorized` | `PaymentAuthorizedHandler` (no-op + log) | WS-2 |
| `payment.failed` | `PaymentFailedHandler` (refactor) | WS-2 |
| `subscription.authenticated` | `SubscriptionAuthenticatedHandler` | WS-3 |
| `subscription.activated` | `SubscriptionActivatedHandler` | WS-3 |
| `subscription.charged` | `SubscriptionChargedHandler` | WS-3 |
| `subscription.halted` | `SubscriptionHaltedHandler` | WS-3 |
| `subscription.cancelled` | `SubscriptionCancelledHandler` | WS-3 |
| `subscription.completed` | `SubscriptionCompletedHandler` | WS-3 |
| `subscription.paused` | `SubscriptionPausedHandler` | WS-3 |
| `subscription.resumed` | `SubscriptionResumedHandler` | WS-3 |
| `transfer.processed` | `TransferProcessedHandler` | WS-4 |
| `transfer.failed` | `TransferFailedHandler` | WS-4 |
| `transfer.reversed` | `TransferReversedHandler` | WS-4 |
| `refund.created` | `RefundCreatedHandler` | WS-5 |
| `refund.processed` | `RefundProcessedHandler` | WS-5 |
| `refund.failed` | `RefundFailedHandler` | WS-5 |
| `payment.dispute.created` | `DisputeCreatedHandler` | WS-6 |
| `payment.dispute.won` | `DisputeWonHandler` | WS-6 |
| `payment.dispute.lost` | `DisputeLostHandler` | WS-6 |
| `payment.dispute.closed` | `DisputeClosedHandler` | WS-6 |
| `settlement.processed` | `SettlementProcessedHandler` | WS-7 |

### 10.4 Existing `ProcessWebhookCommandHandler`

Becomes a thin shim that calls `IWebhookDispatcher.DispatchAsync(...)`. Backwards-compatible; no controller changes.

### 10.5 Admin Commands & Queries

| Name | Type | Purpose |
|------|------|---------|
| `RetryWebhookEventCommand(Guid)` | Command | Re-runs the dispatcher for a `Failed` event |
| `MarkWebhookEventResolvedCommand(Guid, string note)` | Command | Force-skip a `Failed` event with audit note |
| `ListWebhookEventsQuery(filters, paging)` | Query | Paginated list for the Webhook Inbox screen |
| `GetWebhookEventDetailQuery(Guid)` | Query | Includes raw body, signature, attempts |

---

## 11. WS-3 — Subscription / Auto-Debit End-to-End

### 11.1 The Recurring-Charge Resolution Problem

Subscription charges arrive without an `order_id`. The existing webhook handler keys off `RazorpayOrderId` to find the `Payment`, so it is structurally unable to handle `subscription.charged`. We introduce a resolver.

### 11.2 New Service: `IRecurringChargePaymentResolver`

> **Purpose:** Given a `subscription.charged` envelope, materialise (or look up) the corresponding `Payment` row and EMI link.
>
> **Action Steps:**
> 1. Extract `subscription_id` and the inner `payment.entity` from the envelope.
> 2. Lookup `AutoDebitMandate` by `RazorpaySubscriptionId`. If missing or not `Active` → throw `RecurringChargeForUnknownMandateException` (handler will mark webhook `Failed` for admin review).
> 3. Look up the next due EMI for `mandate.LoanId` (status `Pending` or `Overdue`, smallest `InstallmentNumber`).
> 4. If a `Payment` already exists with `RazorpayPaymentId == payment.id` → return it (idempotent replay).
> 5. Otherwise create a new `Payment`:
>    - `PaymentType = AutoDebit`
>    - `Status = Captured`
>    - `Receipt = "AD:{mandateId}:{installmentNumber}"` (server-side namespacing keeps recurring-charge receipts disjoint from one-time-payment receipts under the existing `IX_Payments_Receipt` unique index)
>    - `RazorpayPaymentId = payment.id`
>    - `Amount = payment.amount / 100m`
> 6. Append `PaymentStatusHistory`.
> 7. Mark the EMI paid via `Emi.RecordPayment(...)`; update `Loan.OutstandingAfterPayment(...)`; close loan if last EMI.
> 8. Update mandate counters: `LastChargedAt`, `LastChargeAmount`, `++TotalChargedCount`.

### 11.3 `SubscriptionAuthenticatedHandler`

- Lookup mandate by `RazorpaySubscriptionId`.
- Call `mandate.Authenticate(razorpaySubscriptionId, razorpayCustomerId, authType, authenticatedAt)` — mapping `authType` (UPI Autopay / NACH / card) and the timestamps from the webhook payload.
- Persist `ConsentDocumentId` if present in payload.
- Notify the borrower via `INotificationSender` (template `auto_debit_authenticated`).

### 11.4 `SubscriptionActivatedHandler`

- Lookup mandate; call `mandate.Activate(activatedAt, nextDebitDate)` using the activation timestamp and first-charge date from the webhook payload (`current_start` / `charge_at`).
- Notify borrower (template `auto_debit_active`).

### 11.5 `SubscriptionChargedHandler`

- Delegate to `IRecurringChargePaymentResolver`.
- On success, emit OTel counter `mandate.charge.success` and notify the borrower.

### 11.6 `SubscriptionHaltedHandler` / `SubscriptionPausedHandler` / `SubscriptionResumedHandler` / `SubscriptionCancelledHandler` / `SubscriptionCompletedHandler`

Each maps to the existing domain method on `AutoDebitMandate`: `Pause()`, `Resume(nextDebitDate)`, `Cancel(reason, cancelledAt)`, `Expire()` (used for both `subscription.halted` after retries and `subscription.completed` at end-of-term). All raise an admin alert via the existing `AdminAlertJob` for terminal states (`Halted`, `Cancelled`).

### 11.7 New Background Job: `MandateStuckJob`

> **Purpose:** Detect mandates stuck in `Created` for > 24 h (borrower abandoned the e-mandate page) and notify them with a resume link; if > 7 days, auto-cancel the Razorpay subscription so the borrower can restart cleanly.

### 11.8 New Borrower Commands

| Command | Notes |
|---------|------|
| `ResumeAutoDebitSetupCommand(loanId)` | Returns the Razorpay short URL for an unfinished mandate (no new subscription created) |
| `PauseAutoDebitCommand(mandateId, reason)` | Calls `IRazorpayService.PauseSubscriptionAsync` (new method) |
| `ResumeAutoDebitCommand(mandateId)` | Calls `IRazorpayService.ResumeSubscriptionAsync` |

### 11.9 New `IRazorpayService` Methods

```csharp
Task PauseSubscriptionAsync(string subscriptionId, CancellationToken ct);
Task ResumeSubscriptionAsync(string subscriptionId, CancellationToken ct);
```

(Pause/Resume are real Razorpay endpoints: `POST /v1/subscriptions/{id}/pause` and `/resume`.)

---

## 12. WS-4 — Transfer Webhooks Replacing Polling

### 12.1 Handlers

| Handler | Action |
|---------|--------|
| `TransferProcessedHandler` | Resolve `DisbursementTransfer` by `RazorpayTransferId`. Call `transfer.MarkAsCompleted(utr, completedAt)`. Set `Source = Webhook`. Append `MerchantFundingLedger` row (`Direction = Disbursement`). |
| `TransferFailedHandler` | Resolve transfer; call `MarkAsFailed(reason)`. Notify admin. |
| `TransferReversedHandler` | New domain method `MarkReversed(reason, reversedAt)` on `DisbursementTransfer`. Open an admin alert; do **not** auto-restart — operator decides. |

### 12.2 Polling Job Becomes Optional

`DisbursementPollingJob` is preserved but only runs when `RazorpayOptions.EnableDisbursementPollingFallback = true`. Default is `true` in Sandbox / `false` in Live.

When both run, an idempotency check (`if (transfer.Status is Completed or Failed) skip`) keeps them race-safe.

### 12.3 Reference-ID Suffix (closes §6.16)

`InitiateDisbursementCommandHandler` now produces `referenceId = $"VCD-{loanId}-{transfer.RetrySuffix}"`. `RetrySuffix` is bumped inside `IncrementRetry()`.

---

## 13. WS-5 — Refund Eventual Consistency + Partial Refunds

### 13.1 Modified Handler: `InitiateRefundCommandHandler`

> **Purpose:** Admin-driven creation of a `Refund` row + Razorpay refund request.
>
> **Action Steps:**
> 1. Load `Payment` (must be `Captured` or `PartiallyRefunded`).
> 2. Validate `command.Amount` (positive; `≤ Payment.Amount - Σ(processed + pending refunds)`).
> 3. Insert `Refund { Status = Initiated, InitiatedBy = adminId }`.
> 4. Call `IRazorpayService.CreateRefundAsync(payment.RazorpayPaymentId, amount, reason)`.
> 5. On success → update `Refund.RazorpayRefundId`, `Status = Pending`, persist.
> 6. On exception → `Status = Failed`, persist, surface error.
>
> **Returns:** `Result<RefundDto>`.

### 13.2 New Webhook Handlers

| Handler | Action |
|---------|--------|
| `RefundCreatedHandler` | Razorpay echoes the create; mark `Status = Pending` + capture `Razorpay`-side fields if not already set. |
| `RefundProcessedHandler` | `Refund.MarkProcessed(arn, processedAt)`. Recompute `Payment.Status` (Captured / PartiallyRefunded / Refunded). If fully refunded and EMI was paid → reverse EMI to `Pending`, re-credit `Loan.OutstandingAmount`. Notify borrower. |
| `RefundFailedHandler` | `Refund.MarkFailed(reason)`. Notify admin. |

### 13.3 New Background Job: `RefundReconcileJob`

For `Pending` refunds older than 24 h, polls `IRazorpayService.GetRefundDetailAsync` (new method) as a defence-in-depth fallback for missed webhooks.

```csharp
Task<RazorpayRefundDetail> GetRefundDetailAsync(string razorpayRefundId, CancellationToken ct);
```

---

## 14. WS-6 — Disputes / Chargebacks

### 14.1 New Aggregate: `Dispute`

Already defined in Part 1 §3.3. Domain methods:

```csharp
public void MarkUnderReview()
public void RecordEvidence(Guid documentId, DateTime submittedAt)
public void MarkWon(string resolution, DateTime closedAt)
public void MarkLost(string resolution, DateTime closedAt)
public void Close(string resolution, DateTime closedAt)
```

### 14.2 Webhook Handlers

| Handler | Action |
|---------|--------|
| `DisputeCreatedHandler` | Insert `Dispute { Status = Open }`; raise admin alert (`AdminAlertJob` queue item severity `High`); freeze any in-flight refund on the same payment. |
| `DisputeWonHandler` | `dispute.MarkWon(...)`; if previously debited from settlement, expect compensating settlement entry — leave reconciliation to mark it. |
| `DisputeLostHandler` | `dispute.MarkLost(...)`; trigger automatic write-off journal entry against the payment via existing accounting hook (Phase 5 audit log). |
| `DisputeClosedHandler` | `dispute.Close(...)`. |

### 14.3 Admin Commands

| Command | Purpose |
|---------|---------|
| `SubmitDisputeEvidenceCommand(disputeId, documentId, note)` | Uploads evidence document + calls `IRazorpayService.SubmitDisputeEvidenceAsync` (new). |
| `EscalateDisputeCommand(disputeId, note)` | Internal-only audit entry; does not call Razorpay. |

### 14.4 New `IRazorpayService` Method

```csharp
Task SubmitDisputeEvidenceAsync(string disputeId, DisputeEvidenceRequest req, CancellationToken ct);
```

Posts to `PUT /v1/disputes/{id}/contest`.

---

## 15. WS-7 — Real Razorpay Settlements + Reconciliation 2.0

### 15.1 Replace Stub `RazorpaySettlementService`

> **Purpose:** Pull settlement records from Razorpay's real API instead of returning empty arrays.
>
> **Action Steps for `GetSettlementsAsync(from, to, ct)`:**
> 1. Loop `GET /v1/settlements?from={fromUnix}&to={toUnix}&count=100&skip={N}` until exhausted.
> 2. For each, fetch `GET /v1/settlements/{id}/recon?count=100&skip=...` to get the per-payment breakdown.
> 3. Materialise as `RazorpaySettlementEntry` records and persist to a new `RazorpaySettlementSnapshot` table (so reconciliation does not re-pull on every run).
>
> **Action Steps for `ImportFromCsvAsync(stream, ct)`:**
> 1. Parse Razorpay's CSV schema (column headers documented inline in `RazorpaySettlementCsvImporter`).
> 2. Validate the file ID via the `settlement_id` column matches the daily report header.
> 3. Upsert into the snapshot table by `settlement_id` (unique).

### 15.2 New Background Job: `SettlementImportJob`

- Cron from `Razorpay:Reconciliation:SettlementFetchCron`.
- Skipped entirely when `Razorpay:Mode = Mock` or `Razorpay:Reconciliation:AutoFetchSettlements = false`.

### 15.3 Reconciliation Engine — Lanes

`ReconciliationEngine` is extended to compute **three independent lanes**:

| Lane | DB rows | Razorpay rows |
|------|---------|---------------|
| **Payments** | `Payment` rows in `Captured/PartiallyRefunded/Refunded` for the period | Settlement entries with `type = payment` |
| **Refunds** | `Refund` rows in `Processed` for the period | Settlement entries with `type = refund` |
| **Subscription invoices** | `Payment` rows where `PaymentType = AutoDebit` | Settlement entries with `type = payment` and `linked_subscription_id ≠ null` |

Each lane produces its own `ReconciliationItem`s with a `Lane` discriminator. The admin Reconciliation screen gains a *lane filter*. (Closes §6.14.)

---

## 16. WS-8 — Funding-Source Ledger + Compliance

### 16.1 `MerchantFundingLedger` Mechanics

- Populated automatically on every successful `transfer.processed` webhook (Direction = `Disbursement`).
- Manually populated by an admin command when topping up Razorpay from Velocity's bank account.
- Background job `BalanceSnapshotJob` writes a daily snapshot row using `IRazorpayService.GetMerchantBalanceAsync` (Direction = `Adjustment`, Amount = 0, BalanceAfter = balance) so the chart on the admin Funding Ledger page has a continuous time series.

### 16.2 Pre-Disbursement Balance Check

Modified `InitiateDisbursementCommandHandler` step (inserted between current steps 3 and 4 from Part 1):

> 3a. Call `IRazorpayService.GetMerchantBalanceAsync()`. If `balance < loan.DisbursedAmount + safetyBuffer`, return `Result.Failure("Insufficient Razorpay balance — top-up required.")` and emit a high-severity admin alert.

Configurable `Razorpay:DisbursementSafetyBufferRupees` (default `₹10,000`) avoids touching the very last rupees in the merchant account.

### 16.3 DPDP Consent Capture

`SetupAutoDebitCommand` now requires a `ConsentText` and `ConsentVersion` and the `IDocumentService` produces a generated PDF (existing service from Phase 6) capturing the consent. The PDF ID is stored in `AutoDebitMandate.ConsentDocumentId`.

### 16.4 Per-Product Mandate Cap

`AutoDebitMandate.MaxAmount` is computed as:

```
MaxAmount = LoanProduct.AutoDebitCapMultiplier ?? 1.5m × Loan.EmiAmount
```

`LoanProduct` (Phase 2 entity) gains `AutoDebitCapMultiplier` (nullable decimal).

---

## 17. EF Core Configurations & Migrations

### 17.1 New `IEntityTypeConfiguration<>` classes

| File | Highlights |
|------|-----------|
| `WebhookEventConfiguration.cs` | Unique index on `RazorpayEventId`; `RawBody` `nvarchar(max)`; soft-delete = **disabled**. |
| `RefundConfiguration.cs` | FK to `Payment` (Restrict on delete). Index `(PaymentId, Status)`. |
| `DisputeConfiguration.cs` | FK to `Payment` and `Document`. Unique index on `RazorpayDisputeId`. |
| `MerchantFundingLedgerConfiguration.cs` | Index `(OccurredAt, Direction)`. |
| `RazorpaySettlementSnapshotConfiguration.cs` | Unique index on `SettlementId`. |

### 17.2 Modified configurations

| File | Change |
|------|--------|
| `PaymentConfiguration.cs` | Add `Refunds` and `Disputes` collections; drop legacy `RefundedAmount` after data migration. |
| `DisbursementTransferConfiguration.cs` | Add `Source`, `LastWebhookEventId`, `RetrySuffix` columns. |
| `AutoDebitMandateConfiguration.cs` | Add `LastChargedAt`, `LastChargeAmount`, `TotalChargedCount`, `MaxAmountOverride`, `ConsentDocumentId`. |

### 17.3 Migrations

1. **`AddRazorpayPlatformEntities`** — adds the four new tables and modifies `DisbursementTransfer` and `AutoDebitMandate`.
2. **`MigrateRefundsAndPaymentStatus`** — adds `Refund` rows from legacy `Payment.RefundedAmount > 0`, then drops the column. Adds `PartiallyRefunded` to the `PaymentStatus` check constraint.

Migrations are written to be **idempotent on Sandbox data** so that wiping and re-running the dev DB is safe.

---

## 18. Cross-Cutting Application Concerns

### 18.1 `BaseCommandHandler` already exists; new handlers inherit it.

### 18.2 Validators (FluentValidation)

Every new command gets a sibling `*CommandValidator` enforcing: positive amounts, reason length ≤ 512, Razorpay ID prefix patterns (`sub_`, `pay_`, `rfnd_`, `dsp_`, `trf_`).

### 18.3 Notifications

| Event | Channel(s) | Recipient | Template |
|-------|-----------|-----------|----------|
| Auto-debit authenticated | Email + SMS | Borrower | `auto_debit_authenticated` |
| Auto-debit activated | Email | Borrower | `auto_debit_active` |
| Auto-debit charge success | SMS | Borrower | `emi_auto_charged` |
| Auto-debit halted (3 failures) | Email + SMS + In-app | Borrower | `auto_debit_halted` |
| Refund processed | Email + SMS | Borrower | `refund_processed` |
| Dispute opened | In-app | Admin queue | `dispute_alert` |
| Disbursement complete | Email + SMS | Borrower | `disbursement_complete` |
| Disbursement failed | Email + In-app | Admin queue | `disbursement_failed` |

### 18.4 OpenTelemetry Metrics (additions to `PaymentMetrics` / new `RazorpayMetrics`)

| Metric | Type | Labels |
|--------|------|--------|
| `razorpay.webhook.events_received` | Counter | `event_type`, `mode` |
| `razorpay.webhook.events_processed` | Counter | `event_type` |
| `razorpay.webhook.events_failed` | Counter | `event_type`, `error_class` |
| `razorpay.webhook.dispatch_duration_ms` | Histogram | `event_type` |
| `razorpay.api.call_duration_ms` | Histogram | `endpoint`, `status_code` |
| `razorpay.api.errors` | Counter | `endpoint`, `status_code` |
| `mandate.charge.success` | Counter | `loan_product_id` |
| `mandate.charge.failure` | Counter | `loan_product_id`, `reason` |
| `refund.processed` | Counter | `partial:true|false` |
| `dispute.opened` | Counter | `reason` |
| `disbursement.completed` | Counter | `source:webhook|polling` |
| `merchant.balance_rupees` | Gauge | — |

### 18.5 Logging

- Log scopes carry `RazorpayEventId`, `RazorpayPaymentId`, `RazorpayTransferId`, `RazorpaySubscriptionId` whenever applicable.
- Serilog destructuring policy strips `Authorization` headers and any property whose name starts with `secret`, `token`, `key_secret`.

---

## 19. Background Jobs Summary

| Job | Cadence | Mode behaviour | Workstream |
|-----|---------|----------------|-----------|
| `DisbursementPollingJob` | Every 5 min | Sandbox: ON; Live: ON only when fallback flag set | WS-4 |
| `MandateStuckJob` | Every 1 h | All modes | WS-3 |
| `RefundReconcileJob` | Every 6 h | All modes | WS-5 |
| `DisputeFollowUpJob` | Every 24 h | All modes | WS-6 |
| `SettlementImportJob` | Cron (default 04:00 IST) | Off in Mock; opt-in in Sandbox; on in Live | WS-7 |
| `BalanceSnapshotJob` | Every 24 h | Off in Mock | WS-8 |
| Existing `ReconciliationJob` | Existing cron | Becomes useful once settlements are real | WS-7 |
| Existing `AdminAlertJob` | Existing cron | Reused for new alert types | WS-3/4/6 |

---

## 18. Delivery Status

> _This section tracks Phase-02 implementation progress against the workstream design above. It is updated incrementally as waves land._

### 18.1 Wave 1 — Webhook Foundation (✅ landed)

The dispatcher-and-handler-registry skeleton called for in §10.1–§10.3 is implemented end-to-end:

| Item | File / Type | Status |
|---|---|---|
| `IRazorpayService.Mode` property | `src/VelocityCredit.Application/Abstractions/IRazorpayService.cs` + impl in `RazorpayService` | ✅ |
| `IRazorpayService.GetMerchantBalanceAsync` | (interface + `RazorpayService` impl using `GET /v1/balance`) | ✅ |
| `IRazorpayService.PauseSubscriptionAsync` / `ResumeSubscriptionAsync` | (`RazorpayService` impl using `POST /v1/subscriptions/{id}/pause\|resume`) | ✅ |
| `IRazorpayService.GetRefundDetailAsync` | (`RazorpayService` impl using `GET /v1/refunds/{id}`) | ✅ |
| `IRazorpayService.SubmitDisputeEvidenceAsync` | (`RazorpayService` impl using `PUT /v1/disputes/{id}/contest`) | ✅ |
| Models: `RazorpayBalanceSnapshot`, `RazorpayRefundDetail`, `DisputeEvidenceRequest` | `src/VelocityCredit.Application/Abstractions/Models/` | ✅ |
| `RazorpayOptionsValidator` (boot-time `IValidateOptions`) | `src/VelocityCredit.Infrastructure/Services/Razorpay/RazorpayOptionsValidator.cs` | ✅ |
| `IWebhookDispatcher` + default impl | `src/VelocityCredit.Application/Abstractions/IWebhookDispatcher.cs`, `…/Services/Razorpay/WebhookDispatcher.cs` | ✅ |
| `IWebhookEventHandler` registry contract | `…/Application/Abstractions/IWebhookEventHandler.cs` | ✅ |
| `IWebhookEventRepository` + EF impl | `…/Application/Abstractions/IWebhookEventRepository.cs`, `…/Infrastructure/Repositories/Admin/WebhookEventRepository.cs` | ✅ |
| `WebhookEventConfiguration` (EF mapping) | `…/Infrastructure/Persistence/Configurations/Admin/WebhookEventConfiguration.cs` | ✅ |
| `IUnitOfWork.WebhookEvents` property | `…/Application/Abstractions/IUnitOfWork.cs` + `UnitOfWork` impl | ✅ |
| EF migration `AddRazorpayWebhookEvents` | `…/Infrastructure/Persistence/Migrations/2026…_AddRazorpayWebhookEvents.cs` | ✅ |
| Initial handlers: `payment.captured`, `payment.authorized`, `payment.failed` | `src/VelocityCredit.Application/Payments/WebhookHandlers/*.cs` | ✅ |
| `ProcessWebhookCommandHandler` refactored to thin shim over dispatcher | `…/Application/Payments/Handlers/ProcessWebhookCommandHandler.cs` | ✅ |
| `ProcessWebhookCommand.SourceIp` field + controller wiring | `…/Application/Payments/Commands/PaymentCommands.cs`, `…/Api/Controllers/PaymentsController.cs` | ✅ |
| `AddRazorpayPlatform` DI extension (auto-discovers handlers) | `…/Infrastructure/DependencyInjection.Razorpay.cs` | ✅ |

#### Delivered behaviours

- **Signature verification** — every inbound body is HMAC-verified against `RazorpayOptions.WebhookSecret` before any persistence side-effect.
- **IP allow-list (Live only)** — Sandbox/Mock skip the check; Live rejects loopback and any address not present in `WebhookIpAllowList`. CIDR ranges (`52.66.0.0/16`) and IPv6-mapped-IPv4 (`::ffff:52.66.241.18`) are supported.
- **Idempotency** — duplicate `RazorpayEventId` deliveries are short-circuited (a) by an `AsNoTracking` lookup before INSERT and (b) by a unique index on `WebhookEvents.RazorpayEventId` for the simultaneous-redelivery race.
- **Audit row durability** — every verified envelope persists a `WebhookEvent` row. On handler exception the change tracker is cleared (so partial domain mutations are not committed alongside the failure marker), the row is marked `Failed` with the truncated stack trace, and the dispatcher returns 200 OK to Razorpay (admin retries via the inbox — Razorpay's own at-least-once redelivery is not used as a backstop because it would amplify cascading failures).
- **Skip vs Process** — handlers signal `HandlerResult.Skipped("reason")` for legitimate non-actions (unknown order, idempotent replay, post-capture replay) so the inbox shows green/gray/red distinctly.
- **No-handler events** — events without a registered handler are ack'd as `Skipped` with reason `"No handler registered for '<event>'"` rather than 4xx'ing back to Razorpay.

#### Test coverage

| Test class | Cases |
|---|---|
| `RazorpayOptionsValidatorTests` | 11 tests — every mode/key/IP/credential/BaseUrl rule, plus aggregation of multiple failures |
| `WebhookDispatcherTests` | 17 tests — signature/IP gating, malformed JSON, missing fields, no-handler skip, processed/skipped/failure outcomes, idempotent replay, IPv4/IPv6/CIDR allow-list, duplicate-handler-registration guard, OperationCanceled propagation |
| `PaymentCapturedHandlerTests` | 7 tests — out-of-order Failed/Refunded/PartiallyRefunded inputs, idempotent replay, unknown order, fee/tax extraction, history row creation |
| `PaymentFailedHandlerTests` | 5 tests — unknown order, idempotent replay, capture-wins guards, success path with reason propagation |
| `PaymentAuthorizedHandlerTests` | 1 smoke test — confirms always-`Processed` outcome |

All 41 new unit tests pass alongside the existing 2,327 (total 2,368 passing, 1 skipped).

### 18.2 Wave 2 — WS-3 Subscription / Auto-Debit (✅ landed)

The recurring-charge resolver and the eight subscription handlers from §11 are implemented end-to-end.

| Item | File / Type | Status |
|---|---|---|
| `IRecurringChargePaymentResolver` | `src/VelocityCredit.Application/Abstractions/IRecurringChargePaymentResolver.cs` | ✅ |
| `RecurringChargePaymentResolver` impl | `src/VelocityCredit.Application/Payments/Services/RecurringChargePaymentResolver.cs` | ✅ |
| `SubscriptionAuthenticatedHandler`, `…ActivatedHandler`, `…ChargedHandler`, `…HaltedHandler`, `…PausedHandler`, `…ResumedHandler`, `…CancelledHandler`, `…CompletedHandler` | `…/Payments/WebhookHandlers/SubscriptionHandlers.cs` | ✅ |
| `IAutoDebitMandateRepository.GetByRazorpaySubscriptionIdAsync` | `…/Application/Abstractions/Repositories/Payments/IAutoDebitMandateRepository.cs` + EF impl | ✅ |
| `IDisbursementTransferRepository.GetByRazorpayTransferIdAsync` | `…/Application/Abstractions/Repositories/Payments/IDisbursementTransferRepository.cs` + EF impl | ✅ |
| `PaymentType.AutoDebit` enum value | `…/Domain/Enums/PaymentType.cs` | ✅ |
| Resolver + handlers DI-registered (auto-discovered via `RegisterWebhookHandlers`) | `…/Infrastructure/DependencyInjection.Razorpay.cs` | ✅ |

**Delivered behaviours.** The resolver chooses the smallest matching unpaid EMI, treats the loan-close-on-final-EMI case correctly, enforces the per-subscription mandate cap via `AutoDebitMandate.RecordCharge`, and is idempotent on replay (`Payment.RazorpayPaymentId` lookup short-circuits). Handlers reject out-of-order events (e.g. `subscription.activated` arriving against an already-Cancelled mandate is `Skipped`, not `Failed`). Halt → mandate `Cancel`; charged-with-unknown-mandate is treated as Skipped at the dispatcher level by the handler. 36 unit tests cover every path.

### 18.3 Wave 3 — WS-4 Transfers / WS-5 Refunds / WS-6 Disputes (✅ landed)

| Item | File / Type | Status |
|---|---|---|
| `RefundConfiguration` (replaces temporary `Ignore<Refund>()` shim) | `…/Persistence/Configurations/Payments/RefundConfiguration.cs` | ✅ |
| `DisputeConfiguration` (replaces temporary `Ignore<Dispute>()` shim) | `…/Persistence/Configurations/Payments/DisputeConfiguration.cs` | ✅ |
| EF migration `AddRazorpayRefundsAndDisputes` | `…/Persistence/Migrations/2026…_AddRazorpayRefundsAndDisputes.cs` | ✅ |
| `IRefundRepository` + `RefundRepository` | `…/Application/Abstractions/Repositories/Payments/IRefundRepository.cs`, `…/Infrastructure/Repositories/Payments/RefundRepository.cs` | ✅ |
| `IDisputeRepository` + `DisputeRepository` | `…/Application/Abstractions/Repositories/Payments/IDisputeRepository.cs`, `…/Infrastructure/Repositories/Payments/DisputeRepository.cs` | ✅ |
| `IUnitOfWork.Refunds` / `Disputes` properties | `…/Application/Abstractions/IUnitOfWork.cs`, `…/Infrastructure/Repositories/UnitOfWork.cs` | ✅ |
| Transfer handlers: `transfer.processed`, `transfer.failed`, `transfer.reversed` | `…/Payments/WebhookHandlers/TransferHandlers.cs` | ✅ |
| Refund handlers: `refund.created`, `refund.processed`, `refund.failed` | `…/Payments/WebhookHandlers/RefundHandlers.cs` | ✅ |
| Dispute handlers: `payment.dispute.created`, `…won`, `…lost`, `…closed` | `…/Payments/WebhookHandlers/DisputeHandlers.cs` | ✅ |
| `InitiateRefundCommandHandler` migrated to first-class `Refund` aggregate | `…/Payments/Handlers/InitiateRefundCommandHandler.cs` | ✅ |
| Domain refinements: `Refund.Initiate` allows `Guid.Empty` for system refunds; `Dispute.MarkWon`/`MarkLost` accept `Open` | `…/Domain/Entities/Payments/Refund.cs`, `Dispute.cs` | ✅ |

**Delivered behaviours.** Disbursement transfers are now driven authoritatively by webhooks — `transfer.processed` writes the UTR via `MarkAsCompleted` and stamps `Source=Webhook` + `LastWebhookEventId`. The polling job remains as a safety net (gap §6.16). Refunds run through the proper aggregate state machine: `Initiated → Pending → Processed`; on `refund.processed` the parent payment recalculates to `PartiallyRefunded` or `Refunded` via `Payment.RegisterRefund`, and **on full refund of an EMI / AutoDebit payment** the EMI is reverted to `Due` and `Loan.OutstandingPrincipal` / `OutstandingAmount` / `PaidEmiCount` are credited (closes §13.4). Razorpay-initiated auto-refunds (failed-payment late-refund) are materialised by the `refund.created` handler when no admin row exists. Disputes follow `Open ↔ UnderReview → Won/Lost/Closed`; redeliveries and out-of-order terminal events are `Skipped` rather than rolled back. 32 unit tests cover the matrix.

### 18.4 Wave 4 — WS-8 Pre-Disbursement Balance Check + Reference-ID Suffix (✅ landed)

| Item | File / Type | Status |
|---|---|---|
| `IDisbursementBalanceGuard` + `DisbursementBalanceCheckResult` | `…/Application/Abstractions/IDisbursementBalanceGuard.cs` | ✅ |
| `DisbursementBalanceGuard` impl | `…/Infrastructure/Services/Razorpay/DisbursementBalanceGuard.cs` | ✅ |
| `RazorpayOptions.DisbursementSafetyBufferRupees` (default ₹10,000) | `…/Infrastructure/Options/RazorpayOptions.cs` | ✅ |
| `InitiateDisbursementCommandHandler` calls the guard before any DB / Razorpay mutation | `…/Application/Payments/Handlers/InitiateDisbursementCommandHandler.cs` | ✅ |
| Reference-ID retry suffix wired via `transfer.BuildReferenceId()` (closes §6.16) | `…/Application/Payments/Handlers/InitiateDisbursementCommandHandler.cs` | ✅ |

**Delivered behaviours.** `InitiateDisbursementCommandHandler` now calls `IDisbursementBalanceGuard.CheckAsync(loan.DisbursedAmount)` immediately after loan-status validation and rejects the request with an admin-friendly `Result.Failure` whenever `balance < amount + buffer`. The reference-id used for retried Razorpay transfers is now `VCD-{loanId-no-dashes}-{retrySuffix}`, so a previously-failed transfer cannot collide with a fresh attempt at the gateway. Six unit tests cover the threshold/buffer matrix (`Sufficient`, `Insufficient`, exact threshold, negative-buffer guard, zero/negative amount).

### 18.5 Wave 5 — Cross-cutting (✅ landed)

| Item | File / Type | Status |
|---|---|---|
| `RazorpayMetrics` (OpenTelemetry meter) | `…/Infrastructure/Services/Razorpay/RazorpayMetrics.cs` | ✅ |
| Dispatcher emits `events_received`, `events_processed`, `events_failed`, `dispatch_duration_ms` | `…/Services/Razorpay/WebhookDispatcher.cs` | ✅ |
| Outbound API instrumentation (`api.call_duration_ms`, `api.errors`) via `RazorpayApiInstrumentationHandler` | `…/Services/Razorpay/RazorpayApiInstrumentationHandler.cs` | ✅ |
| `MockRazorpayService` (§9.3) wired into DI for `RazorpayMode.Mock` | `…/Infrastructure/Services/MockRazorpayService.cs`, `…/DependencyInjection.Razorpay.cs` | ✅ |
| Borrower commands `PauseAutoDebitCommand` / `ResumeAutoDebitCommand` + handlers + validators | `…/Payments/Commands/PaymentCommands.cs`, `…/Payments/Handlers/PauseAutoDebitCommandHandler.cs`, `…/Payments/Handlers/ResumeAutoDebitCommandHandler.cs`, `…/Payments/Validators/PaymentCommandValidators.cs` | ✅ |
| Admin dispute commands `SubmitDisputeEvidenceCommand` / `EscalateDisputeCommand` + handlers + validators | `…/Payments/Commands/PaymentCommands.cs`, `…/Payments/Handlers/DisputeAdminCommandHandlers.cs`, `…/Payments/Validators/PaymentCommandValidators.cs` | ✅ |
| Admin webhook commands & queries (`RetryWebhookEventCommand`, `MarkWebhookEventResolvedCommand`, `ListWebhookEventsQuery`, `GetWebhookEventDetailQuery`) | `…/Payments/Commands/PaymentCommands.cs`, `…/Payments/Queries/PaymentQueries.cs`, `…/Payments/Handlers/WebhookEventAdminCommandHandlers.cs`, `…/Payments/Handlers/WebhookEventQueryHandlers.cs` | ✅ |
| `IWebhookDispatcher.RetryAsync(Guid)` exposed for admin retries | `…/Application/Abstractions/IWebhookDispatcher.cs`, `…/Services/Razorpay/WebhookDispatcher.cs` | ✅ |
| `MerchantFundingLedger` EF mapping + migration + repo + UoW property; `transfer.processed` writes a Disbursement row | `…/Persistence/Configurations/Admin/MerchantFundingLedgerConfiguration.cs`, `2026…_AddMerchantFundingLedger.cs`, `…/Repositories/Admin/MerchantFundingLedgerRepository.cs`, `…/WebhookHandlers/TransferHandlers.cs` | ✅ |
| `BalanceSnapshotJob` (§16.1) — daily merchant-balance refresh + gauge update | `…/Jobs/BalanceSnapshotJob.cs` | ✅ |
| `RefundReconcileJob` (§13.3) — sweeps `Pending` refunds older than threshold and applies Razorpay-side state | `…/Jobs/RefundReconcileJob.cs` | ✅ |
| `MandateStuckJob` (§11.7) — flags mandates stuck in `Created` past threshold | `…/Jobs/MandateStuckJob.cs` | ✅ |
| Background-job options (`BalanceSnapshot`, `RefundReconcile`, `MandateStuck`) | `…/Infrastructure/Options/BackgroundJobOptions.cs` | ✅ |

**Delivered behaviours.**

- **Borrower-initiated pause/resume.** `PauseAutoDebitCommandHandler` and `ResumeAutoDebitCommandHandler` enforce that the caller's `Borrower.Id` matches `AutoDebitMandate.BorrowerId` (404-style leak prevention), require `Active` ↔ `Paused` transitions, are idempotent on replay, call `IRazorpayService.PauseSubscriptionAsync` / `ResumeSubscriptionAsync` first, and only then transition the local aggregate (so a Razorpay 5xx leaves the mandate untouched). FluentValidation rejects an empty mandate id.
- **Admin dispute commands.** `SubmitDisputeEvidenceCommand` resolves the local `Dispute`, validates the `Document`, calls `IRazorpayService.SubmitDisputeEvidenceAsync` with a populated `DisputeEvidenceRequest`, and on success transitions to `UnderReview` via `Dispute.SubmitEvidence`. `EscalateDisputeCommand` is purely audit-bearing: it produces a structured log line and surfaces an admin notification without mutating dispute state.
- **Admin webhook ops.** The Webhook Inbox now has a paginated `ListWebhookEventsQuery`, a `GetWebhookEventDetailQuery` that returns the full envelope incl. `LastError` + `Account/Razorpay/RelatedEntity` ids, a `RetryWebhookEventCommand` that re-runs the originally failed handler in-process (re-using the persisted raw body, transitioning `Failed → Dispatched → Processed/Failed/Skipped` and incrementing `AttemptCount`), and a `MarkWebhookEventResolvedCommand` for permanently closing-out poison events as `Skipped` with an audit note. Page size is clamped (1..200), page number is clamped (≥ 1).
- **Outbound API metrics.** Every request from the typed `Razorpay` HttpClient passes through `RazorpayApiInstrumentationHandler`, which records `razorpay.api.call_duration_ms` (histogram, tagged `endpoint`/`method`/`status`) and `razorpay.api.errors` (counter, with `error_class=transport` for thrown exceptions and `status=4xx/5xx` for HTTP failures). Razorpay-style ids are collapsed to `:id` in the `endpoint` tag to keep label cardinality low.
- **`MockRazorpayService`.** When `Razorpay:Mode = Mock` the DI factory in `AddRazorpayPlatform` wires the in-process double instead of the live HTTP client. The mock satisfies every `IRazorpayService` member from thread-safe in-memory state, generates monotonic ids (`order_mock_…`, `pay_mock_…`, `trf_mock_…`, `sub_mock_…`, `rfnd_mock_…`), pre-seeds a `processed` transfer detail so the polling job converges, decrements its merchant-balance counter on each transfer (clamped at zero), and uses production-grade HMAC-SHA256 for both payment and webhook signature verification.
- **Funding-ledger wire-up.** `transfer.processed` now appends a `MerchantFundingLedger` row via `RecordDisbursement(...)` with a unique `(Source, ReferenceId)` key (`RazorpayWebhook:transfer.processed` + the Razorpay transfer id). Webhook redeliveries that pass the transfer-status idempotency guard still cannot double-post the ledger because of an explicit `GetByReferenceAsync` short-circuit + a unique filtered index.
- **Background jobs.** Three new `BackgroundService`s register through `AddHostedService`:
  - `BalanceSnapshotJob` (default daily at 00:15 UTC) refreshes `RazorpayMetrics.SetMerchantBalance` from `IRazorpayService.GetMerchantBalanceAsync`.
  - `RefundReconcileJob` (default hourly) calls `IRefundRepository.GetPendingOlderThanAsync(t)` for refunds older than `RefundReconcile.PendingThresholdHours` (24 h default) and applies Razorpay-side `processed`/`failed` resolutions when the webhook never arrived.
  - `MandateStuckJob` (default hourly) calls `IAutoDebitMandateRepository.GetStuckCreatedOlderThanAsync(t)` for the `MandateStuck.StuckThresholdHours` window and emits structured warnings for ops dashboards.

#### Test coverage roll-up

All **2,496 unit tests pass** (1 skipped). New per-wave additions in this push:

| Test class | Cases |
|---|---|
| `PauseResumeAutoDebitHandlerTests` | 13 — pause/resume happy path, idempotent paused/active, ownership leak guard, status-other-than-Active/Paused, Razorpay failure does not transition local state, unauthenticated user, next-debit retention on resume |
| `DisputeAdminCommandHandlerTests` | 9 — submit evidence happy path + 4 failure modes (not found, missing doc, wrong status, Razorpay throws), dispute id missing guard, escalate happy + 2 failures |
| `WebhookEventAdminHandlerTests` | 8 — retry success/failure, mark-resolved success/failure (not found, blank note, already processed), list pagination clamping, detail mapping + not-found |
| `MockRazorpayServiceTests` | 16 — order id format & uniqueness, paise rounding, payment & webhook signature verification (positive + negative paths), transfer balance decrement & clamp, sub/refund/dispute/pause/resume happy paths |
| `WebhookDispatcherTests` (new) | +5 — `RetryAsync`: not-found, wrong-status, success, handler-throws-again, no-handler-skip |
| `TransferHandlersTests` (new) | +1 — `transfer.processed` appends a single ledger row even on redelivery |

#### Temporary shims that remain (out of scope for Phase 02)

The following items are explicitly deferred to a future settlement-focused phase; they are tracked for visibility only and do not block any of the now-functional webhook + recurring-charge + refund + dispute + balance-check + funding-ledger flows.

- `RazorpaySettlementsApiClient` (§15.1) — direct `GET /v1/settlements` poller; settlement reconciliation today still flows through the existing CSV import path.
- `SettlementImportJob` (§15.2) — orchestration of the daily settlement reconciliation lane.
- Reconciliation Engine 2.0 lane separation (§15.3) — the existing Phase-05 reconciliation engine is reused unchanged.
- Polly resilience pipeline (§9.2) — `RazorpayService` still uses the default HttpClient retry semantics (none beyond TCP). HMAC verification, idempotent webhook handling, and the per-call instrumentation already deliver the safety properties the pipeline would underpin; layering Polly is a contained follow-up.

### 18.6 Wave 6 — PR review hardening (✅ landed)

Tightening pass on top of Wave 5 in response to PR review feedback. No new
features; each item closes a correctness or consistency gap.

| Item | File / Type | Status |
|---|---|---|
| Shared `IRefundFinalizer` runs the parent-payment + EMI/loan reversal so `RefundReconcileJob` matches the webhook path (closes the “processed refund leaves payment Captured” gap) | `…/Application/Payments/Services/RefundFinalizer.cs`, `…/WebhookHandlers/RefundHandlers.cs`, `…/Infrastructure/Jobs/RefundReconcileJob.cs` | ✅ |
| `Document.RazorpayDocumentId` (nullable, unique sparse index) — dispute evidence now sends the Razorpay-issued `doc_*` id (never an internal GUID); handler fails fast with a clear error if the document was not mirrored | `…/Domain/Entities/Lending/Document.cs`, `…/Persistence/Configurations/Lending/DocumentConfiguration.cs`, `2026…_AddRazorpayDocumentIdToDocuments.cs`, `…/Payments/Handlers/DisputeAdminCommandHandlers.cs` | ✅ |
| Closed-loan refund safety — `RefundFinalizer` no longer mutates `Loan.OutstandingPrincipal/Amount` or `Emi` fields when the loan is already `Closed`; emits a structured error log for manual reconciliation, leaving the refund row as the source of truth | `…/Application/Payments/Services/RefundFinalizer.cs` | ✅ |
| `InitiateRefundCommandHandler` no longer writes a no-op `(FromStatus == ToStatus)` `PaymentStatusHistory` row; the `Refund` aggregate is the audit trail for refund initiation | `…/Application/Payments/Handlers/InitiateRefundCommandHandler.cs` | ✅ |
| `AddRazorpayPlatform` is genuinely idempotent — every registration uses `TryAdd*` and per-event handlers go through `TryAddEnumerable` so a second invocation is a true no-op | `…/Infrastructure/DependencyInjection.Razorpay.cs` | ✅ |
| Razorpay typed-HttpClient now resolves `IOptionsMonitor<RazorpayOptions>.CurrentValue` per request, so `KeyId` / `KeySecret` rotation is picked up without a process restart | `…/Infrastructure/DependencyInjection.Razorpay.cs` | ✅ |

#### New tests (this wave)

- `RefundFinalizerTests` — 6 cases:
  1. partial refund marks payment `PartiallyRefunded`,
  2. full refund marks payment `Refunded`,
  3. EMI / AutoDebit full refund reverses EMI to `Due` and credits loan outstanding,
  4. **closed-loan branch — EMI and loan are NOT mutated** (regression guard for the inconsistent-state bug),
  5. parent payment missing → returns `false`,
  6. caller passing a non-`Processed` refund throws.
- `DisputeAdminCommandHandlerTests` — +2 cases:
  1. evidence document with no `RazorpayDocumentId` is rejected before the Razorpay call,
  2. `OtherDocumentIds` payload contains exactly the Razorpay `doc_*` id (not the internal GUID).

Total unit-test count: **2,504 passing** (1 skipped).

---

> Continue to [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) for the API endpoints, DTO contracts, borrower-app screens, admin-app screens, JS interop, and end-to-end sequence diagrams.
