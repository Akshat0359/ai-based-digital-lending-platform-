# Razorpay Completion — Part 3 — API & Frontend End-to-End

> **Audience:** Developers implementing the Razorpay completion phase
> **Prerequisites:** Read [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) and [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) first
> **Companion documents:**
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)

This part is the **end-to-end** view: every borrower screen, every admin screen, every JavaScript interop point, every API endpoint, every CQRS message they invoke, and the full request/response shapes — with sequence diagrams that thread the eight workstreams from the user's first click all the way through Razorpay and back.

---

## 20. API Layer — Endpoint Matrix

### 20.1 Borrower API (`VelocityCredit.Api`) — additions and modifications

| # | Method | Route | Auth Policy | Workstream | Body / Query |
|---|--------|-------|-------------|-----------|--------------|
| B1 | `POST` | `/api/v1/payments/auto-debit/{loanId}/setup` *(modified)* | `Payments.ManageOwn` | WS-3, WS-8 | `{ consentVersion: string, consentAccepted: bool }` |
| B2 | `POST` | `/api/v1/payments/auto-debit/{loanId}/resume-setup` *(new)* | `Payments.ManageOwn` | WS-3 | none → returns Razorpay short URL |
| B3 | `POST` | `/api/v1/payments/auto-debit/{mandateId}/pause` *(new)* | `Payments.ManageOwn` | WS-3 | `{ reason: string }` |
| B4 | `POST` | `/api/v1/payments/auto-debit/{mandateId}/resume` *(new)* | `Payments.ManageOwn` | WS-3 | none |
| B5 | `GET`  | `/api/v1/payments/auto-debit/{loanId}/charges` *(new)* | `Payments.ManageOwn` | WS-3 | `?pageNumber&pageSize` |
| B6 | `GET`  | `/api/v1/payments/{paymentId}/refunds` *(new)* | `Payments.ManageOwn` | WS-5 | none |
| B7 | `POST` | `/api/v1/payments/webhook` *(modified — now delegates to dispatcher)* | AllowAnonymous + IP allow-list + HMAC | WS-2..7 | raw |

`/payments/create-order` and `/payments/verify` keep the same routes and the same server-computed `IdempotencyKey` (`vc-emi-{LoanId}-{EmiId}` / `vc-foreclosure-{LoanId}`) — those are already collision-safe. Only their handlers gain the `IRazorpayService.Mode` awareness for logging.

### 20.2 Admin API (`VelocityCredit.AdminApi`) — additions and modifications

| # | Method | Route | Auth Policy | Workstream |
|---|--------|-------|-------------|-----------|
| A1 | `GET`  | `/api/v1/admin/webhooks` *(new)* | `Admin.Webhooks.View` | WS-2 |
| A2 | `GET`  | `/api/v1/admin/webhooks/{id}` *(new)* | `Admin.Webhooks.View` | WS-2 |
| A3 | `POST` | `/api/v1/admin/webhooks/{id}/retry` *(new)* | `Admin.Webhooks.Retry` | WS-2 |
| A4 | `POST` | `/api/v1/admin/webhooks/{id}/resolve` *(new)* | `Admin.Webhooks.Resolve` | WS-2 |
| A5 | `POST` | `/api/v1/admin/payments/{id}/refund` *(modified)* | `Admin.Payments.Refund` | WS-5 |
| A6 | `GET`  | `/api/v1/admin/refunds` *(new)* | `Admin.Payments.View` | WS-5 |
| A7 | `GET`  | `/api/v1/admin/refunds/{id}` *(new)* | `Admin.Payments.View` | WS-5 |
| A8 | `GET`  | `/api/v1/admin/disputes` *(new)* | `Admin.Disputes.View` | WS-6 |
| A9 | `GET`  | `/api/v1/admin/disputes/{id}` *(new)* | `Admin.Disputes.View` | WS-6 |
| A10 | `POST` | `/api/v1/admin/disputes/{id}/evidence` *(new)* | `Admin.Disputes.SubmitEvidence` | WS-6 |
| A11 | `POST` | `/api/v1/admin/disputes/{id}/escalate` *(new)* | `Admin.Disputes.Escalate` | WS-6 |
| A12 | `GET`  | `/api/v1/admin/funding-ledger` *(new)* | `Admin.Funding.View` | WS-8 |
| A13 | `POST` | `/api/v1/admin/funding-ledger/topup` *(new)* | `Admin.Funding.Record` | WS-8 |
| A14 | `GET`  | `/api/v1/admin/funding-ledger/balance` *(new)* | `Admin.Funding.View` | WS-8 |
| A15 | `GET`  | `/api/v1/admin/razorpay/settings` *(new — read-only)* | `Admin.Diagnostics.View` | WS-1 |
| A16 | `GET`  | `/api/v1/admin/reconciliation/lanes` *(new — list lanes for filter dropdown)* | `Admin.Reconciliation.View` | WS-7 |
| A17 | `POST` | `/api/v1/admin/disbursements/{id}/retry` *(modified — now sets retry suffix)* | `Admin.Disbursements.Retry` | WS-4 |

### 20.3 Authorization Policies

New policy names added to `AdminPolicyNames` (following the existing nested-class `Admin.<Area>.<Action>` convention used by `AdminPolicyNames.Roles.View = "Admin.Roles.View"` etc.):

```csharp
AdminPolicyNames.Webhooks    : View, Retry, Resolve            // "Admin.Webhooks.View" …
AdminPolicyNames.Disputes    : View, SubmitEvidence, Escalate  // "Admin.Disputes.View" …
AdminPolicyNames.Funding     : View, Record                    // "Admin.Funding.View" …
AdminPolicyNames.Diagnostics : View                            // "Admin.Diagnostics.View"
```

Naming uses `Admin.Diagnostics.View` rather than `System.Diagnostics` to (a) follow the established repo convention and (b) avoid colliding with the .NET `System.Diagnostics` namespace in mental model and code search.

Policies map to the existing `Administrator` and `FinanceOps` roles via `AdminAuthorizationPolicyExtensions.Phase5.cs`.

---

## 21. DTO Contracts (Contracts Project)

### 21.1 New DTOs in `VelocityCredit.Contracts/Payments`

```csharp
public sealed record RefundDto(
    Guid Id, Guid PaymentId, string? RazorpayRefundId,
    decimal Amount, string Currency, string Reason, string Status,
    DateTime InitiatedAt, DateTime? ProcessedAt, string? ArnNumber,
    string? FailureReason);

public sealed record DisputeDto(
    Guid Id, Guid PaymentId, string RazorpayDisputeId, decimal Amount,
    string Reason, string Status, DateTime RaisedAt, DateTime? RespondBy,
    Guid? EvidenceDocumentId, DateTime? EvidenceSubmittedAt, string? Resolution);

public sealed record AutoDebitChargeDto(
    Guid PaymentId, int InstallmentNumber, decimal Amount,
    string Status, DateTime ChargedAt);

public sealed record AutoDebitMandateStatusDto(
    Guid Id, string Status, string? RazorpaySubscriptionId,
    DateTime? AuthorizedAt, DateTime? ActivatedAt,
    decimal MaxAmount, int TotalChargedCount,
    DateTime? LastChargedAt, decimal? LastChargeAmount,
    Guid? ConsentDocumentId);
```

### 21.2 New DTOs in `VelocityCredit.Contracts/Admin`

```csharp
public sealed record WebhookEventListItemDto(
    Guid Id, string EventType, string Status, DateTime ReceivedAt,
    int AttemptCount, string? RelatedEntityType, Guid? RelatedEntityId);

public sealed record WebhookEventDetailDto(
    Guid Id, string RazorpayEventId, string EventType, string Status,
    string Signature, string RawBody, DateTime ReceivedAt,
    DateTime? ProcessedAt, int AttemptCount, string? LastError,
    string? RelatedEntityType, Guid? RelatedEntityId);

public sealed record FundingLedgerEntryDto(
    Guid Id, DateTime OccurredAt, string Direction, decimal Amount,
    decimal? BalanceAfter, string Source, string? ReferenceId,
    Guid? RelatedDisbursementTransferId, string? Notes);

public sealed record RazorpaySettingsDto(
    string Mode, string KeyIdMasked, string WebhookSecretFingerprint,
    bool DisbursementPollingFallback, bool AutoFetchSettlements,
    int WebhookIpAllowListCount);
```

The `KeyId` is masked as `rzp_test_****1234` (last 4 only).

---

## 22. Borrower Frontend — Blazor Screens

The borrower app lives in `src/VelocityCredit.Ui` (component library) hosted by `VelocityCredit.Web`. We touch four existing screens and add one new screen. All screens use **MudBlazor** components and follow the existing `*.razor` + `*.razor.cs` partial-class pattern.

### 22.1 Modified — `PayEmi.razor` *(WS-2 webhook awareness, idempotency)*

**Route:** `/my-loans/{LoanId}/pay/{EmiId}` (unchanged).

**Changes:**
- The existing server-computed `IdempotencyKey = "vc-emi-{LoanId}-{EmiId}"` (set inside `CreatePaymentOrderCommand` itself) is already collision-safe across borrowers — no client-supplied key is involved.
- After Checkout returns, the page polls `GET /payments/{id}` every 2 s for up to 30 s **until status reaches a terminal state** (`Captured` or `Failed`). This handles the race where the synchronous `/verify` call did not run (modal abandoned mid-flight) but the webhook eventually marks the payment.
- New error banner if the server returns *"signature mismatch"* (rare; instructs the borrower to refresh and try again).

**Sequence diagram (sync + webhook-rescue path):**

```
Borrower → PayEmi.razor          : click "Pay ₹{amount}"
PayEmi.razor → POST /payments/create-order
PayEmi.razor → razorpayInterop.openCheckout(orderId, ...)
razorpayInterop → Razorpay JS SDK
Razorpay JS SDK → Razorpay Servers (UPI / Card / NB)
Razorpay Servers → Razorpay JS SDK : { paymentId, signature }
razorpayInterop → PayEmi.razor : success
PayEmi.razor → POST /payments/verify
   ├─ on success → redirect /payment-receipt/{id}
   └─ on failure → poll GET /payments/{id} (webhook may capture)
                       └─ on Captured → redirect to receipt
                       └─ on Failed   → redirect to /payment-failed
```

### 22.2 Modified — `AutoDebitSetup.razor` *(WS-3, WS-8)*

**Route:** `/my-loans/{LoanId}/auto-debit` (unchanged).

**Changes:**
- New step 1: **Consent dialog** with the e-mandate text and a checkbox; the version string is bound to a constant (`AutoDebitConsent.V1`). Submitting calls `POST /payments/auto-debit/{loanId}/setup` with the consent payload.
- The returned `AuthorizationUrl` is opened in a **new tab** (so the borrower's session in our app is preserved). After opening, the page transitions into a polling state that reads `GET /payments/auto-debit/{loanId}` every 5 s, waiting for `Status = Active` driven by the `subscription.activated` webhook.
- If the borrower closes the tab without finishing, after 60 s the page shows a **"Resume setup"** button that calls `/payments/auto-debit/{loanId}/resume-setup` and re-opens the same hosted URL (no new subscription is created).

### 22.3 New — `AutoDebitStatus.razor` *(WS-3)*

**Route:** `/my-loans/{LoanId}/auto-debit/status`.

**Layout (MudBlazor):**

| Section | Component |
|---------|-----------|
| Header | `MudCard` with mandate ID, status chip, max amount |
| Counters | `MudPaper` row: total charges, last charged on, next expected charge |
| Action buttons | `Pause`, `Resume`, `Cancel` (calls B3/B4 + existing cancel endpoint) |
| Charge history | `MudTable` paginated via `GET /payments/auto-debit/{loanId}/charges` |

Linked from `Dashboard.razor` and from `MyLoans.razor` (chip on each loan card).

### 22.4 Modified — `DisbursementStatus.razor` *(WS-4)*

**Route:** `/my-loans/{LoanId}/disbursement` (unchanged).

**Changes:**
- Timeline gains a **"Last updated by"** row showing `Source` (Webhook / Polling). Purely informational; useful for support.
- Added a `MudAlert` warning when `Status = Failed` with a *"Contact support"* CTA wired to the existing in-app chatbot.
- Long-poll interval reduced from 30 s to 5 s while `Status ∈ {Initiated, Processing}` because webhook-driven updates land within seconds in Live mode.

### 22.5 Modified — `PaymentDetail` (refunds visibility) *(WS-5)*

The existing detail page (rendered through `PaymentReceipt.razor` / `PaymentHistory.razor` drill-down) gains a **Refunds** section listing each `RefundDto` with its status timeline. Calls `GET /payments/{id}/refunds`.

### 22.6 RazorpayInterop JS Contract — extension

`src/VelocityCredit.Ui/Services/RazorpayInterop.cs` already wraps `window.razorpayInterop.openCheckout(...)`. Two additions:

| Method | Use |
|--------|-----|
| `openHostedUrlInNewTab(url)` | Used by Auto-Debit Setup; falls back to `Navigation.NavigateTo(url, forceLoad: true)` when popup is blocked |
| `prefersReturnTo(url)` | Sets `localStorage.razorpay_return_to`; the Auto-Debit Status page reads it on load and removes it |

The JS file `src/VelocityCredit.Web/wwwroot/js/razorpay-checkout.js` adds:

```js
window.razorpayInterop.openHostedUrlInNewTab = function (url) {
    var win = window.open(url, '_blank', 'noopener,noreferrer');
    if (!win) { window.location.href = url; }
};
```

No other JS changes are required — the Razorpay Subscriptions hosted page handles the entire e-mandate UX.

### 22.7 New ApiClient methods (`VelocityCredit.ApiClient`)

`IPaymentsApiClient` gains:

```csharp
Task<ApiResponse<AutoDebitMandateStatusDto>> GetAutoDebitStatusAsync(Guid loanId);
Task<ApiResponse<AutoDebitSetupDto>> ResumeAutoDebitSetupAsync(Guid loanId);
Task<ApiResponse<bool>> PauseAutoDebitAsync(Guid mandateId, string reason);
Task<ApiResponse<bool>> ResumeAutoDebitAsync(Guid mandateId);
Task<ApiResponse<PagedResult<AutoDebitChargeDto>>> GetAutoDebitChargesAsync(Guid loanId, int page, int size);
Task<ApiResponse<IReadOnlyList<RefundDto>>> GetPaymentRefundsAsync(Guid paymentId);
```

Each is a thin `_http.PostAsJsonAsync` / `GetFromJsonAsync` call with the standard `ApiResponse<T>` envelope.

---

## 23. Admin Frontend — Blazor Screens

The admin app lives in `src/VelocityCredit.AdminUi` hosted by `VelocityCredit.AdminWeb`. We touch three existing screens and add five new screens.

### 23.1 New — `AdminWebhookInbox.razor` *(WS-2)*

**Route:** `/admin/webhooks`.

**Purpose:** Replaces the silent ignore-everything behaviour with a live audit trail. Operators can see every event Razorpay sent, replay failures, mark stale events resolved.

**Layout:**

| Region | Content |
|--------|---------|
| Top toolbar | Filter chips: status (`Received` / `Dispatched` / `Processed` / `Failed` / `Skipped`), event type (multi-select), date range |
| Main | `MudDataGrid` columns: ReceivedAt, EventType, Status, RelatedEntity, AttemptCount, Actions |
| Row click | Opens `AdminWebhookEventDetailDrawer` with raw JSON viewer and **Retry** + **Mark resolved** buttons |

**Calls:** `GET /admin/webhooks`, `GET /admin/webhooks/{id}`, `POST /admin/webhooks/{id}/retry`, `POST /admin/webhooks/{id}/resolve`.

### 23.2 Modified — `AdminPayments.razor` (refund drawer) *(WS-5)*

A new `AdminRefundDrawer.razor` is opened by clicking *"Refund"* on the existing payment grid. Drawer fields:

- `MudNumericField` for `Amount` (default = full available; max = `Payment.Amount - Σ(processed + pending refunds)`).
- `MudTextField` for `Reason`.
- Live preview: *"This will leave the payment in **PartiallyRefunded** state with ₹X remaining."*
- Refund history `MudTimeline` showing all prior `Refund` rows for this payment.

### 23.3 New — `AdminDisputes.razor` *(WS-6)*

**Route:** `/admin/disputes`.

**Layout:**

| Region | Content |
|--------|---------|
| Tabs | Open · UnderReview · Won · Lost · Closed |
| Grid | Columns: PaymentNumber, Borrower, Amount, Reason, RaisedAt, RespondBy (red if < 24 h), Status |
| Row click | Opens `AdminDisputeDetail.razor` |

### 23.4 New — `AdminDisputeDetail.razor` *(WS-6)*

**Route:** `/admin/disputes/{Id}`.

Sections:

- **Summary** card (amount, reason, status, deadline).
- **Linked payment** (clickable to admin payment detail).
- **Evidence upload** — `MudFileUpload` reusing the existing `IDocumentService` from Phase 6. POSTs to `A10`.
- **Timeline** of `WebhookEvent` rows scoped to this dispute (uses the new `RelatedEntityType + RelatedEntityId` filter on the webhook query).
- **Escalate** button (admin-only audit note; calls `A11`).

### 23.5 New — `AdminFundingLedger.razor` *(WS-8)*

**Route:** `/admin/funding-ledger`.

| Region | Content |
|--------|---------|
| KPI strip | Current Razorpay balance, 30-day disbursed, 30-day topped-up, projected runway (balance / 7-day-avg-disbursed) |
| Chart | `MudChart` line: balance over time |
| Grid | Ledger entries with filters (`Direction`, date range) |
| FAB | *Record top-up* — opens dialog to insert a manual `TopUp` entry (UTR, amount, source bank account) |

### 23.6 New — `AdminRazorpaySettings.razor` *(WS-1)*

**Route:** `/admin/razorpay/settings`.

A read-only diagnostics page so operators can verify which mode the running instance is in without redeploying. Shows:

- `Mode` chip (color: Mock=grey, Sandbox=amber, Live=green).
- `KeyIdMasked` (`rzp_live_****abcd`).
- `WebhookSecretFingerprint` (first 8 chars of HMAC of webhook secret — never the secret itself).
- `WebhookIpAllowListCount`.
- Live health-check ping latency.
- *"Recent webhook events (5)"* preview linking to Webhook Inbox.

This screen is the operational confirmation that **only configuration moved us between Sandbox and Live**.

### 23.7 Modified — `AdminDisbursements.razor` *(WS-4)*

- Grid gains a `Source` column (icon: 🪝 webhook / ⏱ polling).
- Detail drawer gains a *"Recent webhook events"* tab pulling from `WebhookEvent` filtered by `RelatedDisbursementTransferId`.
- *"Retry"* dialog now shows the suffix that will be applied (`VCD-{loanId}-{retrySuffix+1}`).

### 23.8 Modified — `AdminReconciliation.razor` *(WS-7)*

- Lane selector (Payments / Refunds / Subscription invoices / All) drives the items grid.
- *"Run reconciliation"* dialog gains a *"Auto-fetch settlements before running"* toggle that calls `IRazorpaySettlementService.GetSettlementsAsync` synchronously instead of relying on the nightly job.
- Discrepancy resolution drawer adds a *"Open related dispute"* link when the Razorpay reason hints at a chargeback.

### 23.9 New AdminApiClient methods

`IAdminPaymentsApiClient`, `IAdminWebhooksApiClient`, `IAdminDisputesApiClient`, `IAdminFundingApiClient` — same `ApiResponse<T>` envelope as elsewhere, registered in `AdminApiClientServiceCollectionExtensions`.

---

## 24. End-to-End Sequence Diagrams

These show the complete vertical from frontend click to Razorpay and back. They are normative; implementations should reproduce these exact sequences.

### 24.1 Disbursement (admin clicks Disburse)

```
AdminDisbursements.razor
   │  click "Disburse" → drawer collects bank fields
   │  POST /api/v1/admin/loans/{loanId}/disburse
   ▼
AdminDisbursementsController
   ▼
InitiateDisbursementCommandHandler
   │  load loan; validate PendingDisbursement
   │  IRazorpayService.GetMerchantBalanceAsync()  ── if insufficient, fail
   │  upsert DisbursementTransfer (Initiated)
   │  IRazorpayService.CreateTransferAsync(referenceId="VCD-{loanId}-{suffix}")
   │  loan.MarkDisbursed(...)            ←   loan goes Active
   │  transfer.MarkAsProcessing(...)
   ▼
   200 OK to AdminDisbursements.razor (drawer closes, grid refreshes)
                                      ⋮
                                      ⋮ (later)
Razorpay sends webhook  transfer.processed
   ▼
PaymentsController.Webhook (AllowAnonymous)
   ▼
WebhookDispatcher
   │  IP allow-list check (Live)
   │  HMAC verify
   │  WebhookEvent INSERT (unique index on RazorpayEventId; SQL Server duplicate-key → skip)
   │  resolve TransferProcessedHandler
   ▼
TransferProcessedHandler
   │  transfer.MarkAsCompleted(utr, completedAt)
   │  transfer.Source = Webhook
   │  insert MerchantFundingLedger row (Direction=Disbursement)
   │  notify borrower (template disbursement_complete)
                                      ⋮
                                      ⋮
Borrower opens DisbursementStatus.razor
   ▼  GET /payments/disbursements/by-loan/{loanId}  (poll every 5 s)
   ▼  timeline shows Completed + UTR
```

### 24.2 EMI Payment (borrower pays)

```
PayEmi.razor
   │  POST /payments/create-order  (server-computed receipt vc-emi-{loanId}-{emiId})
   ▼  CreatePaymentOrderCommandHandler
       │  IRazorpayService.CreateOrderAsync
       │  Payment row in Processing
   ▼  returns PaymentOrderDto
PayEmi.razor → razorpayInterop.openCheckout
   ▼  Razorpay Checkout UPI/Card/NB
   ▼  handler returns { paymentId, orderId, signature }
PayEmi.razor → POST /payments/verify
   ▼  VerifyPaymentCommandHandler  (HMAC verify; MarkAsCaptured; EMI paid; loan outstanding ↓)
   ▼  200 OK → redirect to /payment-receipt/{id}

Concurrently (defence-in-depth)
Razorpay → POST /payments/webhook (event payment.captured)
   ▼ WebhookDispatcher → PaymentCapturedHandler
   ▼ idempotent — payment already Captured → no-op
```

### 24.3 Auto-Debit Setup → First Charge

```
AutoDebitSetup.razor
   │  consent dialog accepted
   │  POST /payments/auto-debit/{loanId}/setup
   ▼  SetupAutoDebitCommandHandler
       │  IRazorpayService.CreateCustomerAsync (if needed)
       │  IRazorpayService.CreateSubscriptionAsync
       │  IDocumentService.GenerateConsentPdf → ConsentDocumentId
       │  AutoDebitMandate row (Created)
   ▼  returns { SubscriptionId, AuthorizationUrl }
AutoDebitSetup.razor → razorpayInterop.openHostedUrlInNewTab(AuthorizationUrl)
   ▼  borrower completes UPI Autopay PIN on Razorpay's hosted page
                                      ⋮
Razorpay → webhook subscription.authenticated
   ▼  SubscriptionAuthenticatedHandler → mandate.Authenticate(subscriptionId, customerId, authType, authenticatedAtUtc)
Razorpay → webhook subscription.activated
   ▼  SubscriptionActivatedHandler → mandate.Activate(activatedAtUtc, nextDebitDate)
                                      ⋮
AutoDebitSetup.razor (polling) sees Active → redirect to /auto-debit/{loanId}/status
                                      ⋮
                                      ⋮ (next billing cycle)
Razorpay → webhook subscription.charged
   ▼  SubscriptionChargedHandler
       │  IRecurringChargePaymentResolver
       │     materialise Payment row (PaymentType=AutoDebit, Captured)
       │     EMI paid, Loan outstanding ↓
       │     mandate counters incremented
   ▼  notify borrower (template emi_auto_charged)
```

### 24.4 Refund (admin issues partial refund)

```
AdminPayments.razor → click "Refund"
AdminRefundDrawer.razor → submit { amount: 500, reason: "duplicate charge" }
   │  POST /admin/payments/{id}/refund
   ▼  InitiateRefundCommandHandler
       │  validate amount ≤ remaining
       │  insert Refund (Initiated)
       │  IRazorpayService.CreateRefundAsync
       │  Refund.Status = Pending
   ▼  200 OK → drawer shows Pending
                                      ⋮
Razorpay → webhook refund.processed
   ▼  RefundProcessedHandler
       │  Refund.MarkProcessed(arn, processedAt)
       │  Payment.RegisterRefund(refund) → Status = PartiallyRefunded
       │  notify borrower (template refund_processed)
AdminPayments.razor (live grid) refreshes via SignalR notification (existing infra) → shows PartiallyRefunded
```

### 24.5 Dispute (chargeback raised)

```
Razorpay → webhook payment.dispute.created
   ▼  DisputeCreatedHandler
       │  insert Dispute (Open)
       │  AdminAlertJob queue → high-severity alert
       │  freeze in-flight refund on this payment
                                      ⋮
Admin opens AdminDisputes.razor → row → AdminDisputeDetail.razor
   │  upload evidence PDF via MudFileUpload
   │  POST /admin/disputes/{id}/evidence
   ▼  SubmitDisputeEvidenceCommandHandler
       │  IDocumentService.StoreAsync → documentId
       │  IRazorpayService.SubmitDisputeEvidenceAsync → PUT /v1/disputes/{id}/contest
       │  dispute.RecordEvidence(documentId, now)
                                      ⋮
Razorpay → webhook payment.dispute.won (or .lost / .closed)
   ▼  DisputeWonHandler / DisputeLostHandler / DisputeClosedHandler
```

### 24.6 Reconciliation (nightly + manual)

```
SettlementImportJob (cron 04:00 IST)
   ▼  IRazorpaySettlementsApiClient.GetSettlementsAsync(yesterday)
   ▼  upsert RazorpaySettlementSnapshot rows

ReconciliationJob (existing) or admin pressing "Run"
   ▼  ReconciliationEngine.RunAsync(yesterday, lanes=[Payments, Refunds, AutoDebit])
       │  for each lane: compare DB vs settlement snapshot
       │  produce ReconciliationReport with ReconciliationItems
                                      ⋮
AdminReconciliation.razor → "View report"
   │  filter by lane, drill into discrepancies
   │  resolve via existing resolve endpoint
```

---

## 25. Wireframe Sketches (text)

### 25.1 Borrower — Auto-Debit Status

```
┌────────────────────────────────────────────────────────────┐
│  Auto-Debit  •  Loan VCL-2026-0042            [Active] ●  │
├────────────────────────────────────────────────────────────┤
│  Mandate ID   sub_NkX3Yz0001                               │
│  Max amount   ₹37,500   Frequency   Monthly                │
│                                                            │
│  Total charges    7    Last charged    2026-04-05  ₹25,000 │
│  Next expected    2026-05-05                               │
│                                                            │
│  [ Pause ]  [ Cancel ]                                     │
├────────────────────────────────────────────────────────────┤
│  Charge history                                            │
│  ─────────────────────────────────────────                 │
│  EMI 7  •  2026-04-05  •  ₹25,000  •  Captured            │
│  EMI 6  •  2026-03-05  •  ₹25,000  •  Captured            │
│  ...                                                       │
└────────────────────────────────────────────────────────────┘
```

### 25.2 Admin — Webhook Inbox

```
┌──────────────────────────────────────────────────────────────────┐
│  Webhook Inbox                                                   │
│  Status: [All ▼]   Type: [All ▼]   Range: [Last 24h ▼]   Search │
├──────────────────────────────────────────────────────────────────┤
│ Received           Type                  Status     Related      │
├──────────────────────────────────────────────────────────────────┤
│ 13:24:11  payment.captured            Processed   Payment …a3f  │
│ 13:21:02  subscription.charged        Processed   Mandate …b91  │
│ 12:58:44  transfer.processed          Processed   Transfer …7d  │
│ 12:14:09  refund.processed            Processed   Refund   …4e  │
│ 11:02:33  payment.dispute.created     Failed [⟳]  Payment …a3f  │
│ ...                                                              │
└──────────────────────────────────────────────────────────────────┘
```

### 25.3 Admin — Razorpay Settings (read-only)

```
┌─────────────────────────────────────────────┐
│  Razorpay  •  This instance                │
├─────────────────────────────────────────────┤
│  Mode                  [SANDBOX]            │
│  Key ID                rzp_test_****1234   │
│  Webhook fingerprint   c1f0e2…             │
│  IP allow-list         0 entries            │
│  Polling fallback      ON                   │
│  Auto-fetch settlements OFF                 │
│  API health            72 ms ✓              │
└─────────────────────────────────────────────┘
```

---

## 26. UX Flows — Edge Cases the UI Must Handle

| Edge case | Borrower screen | Admin screen | Resolution UX |
|-----------|----------------|---------------|---------------|
| Razorpay Checkout cancelled | `PayEmi.razor` | — | Stay on page; show *"You cancelled the payment. You can retry."* (existing behaviour preserved) |
| Auto-debit hosted page abandoned | `AutoDebitSetup.razor` | — | After 60 s show *"Resume setup"* button |
| Subscription `halted` after 3 failures | `AutoDebitStatus.razor` | `AdminWebhookInbox` | Banner *"Auto-debit halted — please retry or set up again"*; admin sees high-severity alert |
| Refund `failed` | `PaymentDetail` | `AdminRefundDrawer` | Borrower sees Failed chip; admin sees retry button |
| Dispute deadline < 24 h | — | `AdminDisputes` | Row turns red; in-app notification to admin |
| Razorpay merchant balance below buffer | — | `AdminDisbursements` + `AdminFundingLedger` | Disbursement disabled; banner *"Top-up Razorpay before disbursing"* |
| Webhook received but no handler registered | — | `AdminWebhookInbox` | Stored as `Skipped`; admin can still see the raw payload |

---

> Continue to [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) for security, testing strategy, sandbox→live cutover playbook, observability, performance, implementation order, and corner cases.

---

## 27. Implementation Status — Phase 03 (this document)

> Updated by the Razorpay-Completion implementation work after the Phase 02
> (application + infrastructure) merge. All references below are to the
> sections numbered earlier in this document.

### 27.1 Backend — DONE ✅

| Section | Item | Status | Notes |
|---------|------|--------|-------|
| §20.1 B2 | `POST /payments/auto-debit/{loanId}/resume-setup` | ✅ | `ResumeAutoDebitSetupCommand` + handler + controller |
| §20.1 B3 | `POST /payments/auto-debit/{mandateId}/pause` | ✅ | Wraps existing `PauseAutoDebitMandateCommand` |
| §20.1 B4 | `POST /payments/auto-debit/{mandateId}/resume` | ✅ | Wraps existing `ResumeAutoDebitMandateCommand` |
| §20.1 B5 | `GET /payments/auto-debit/{loanId}/charges` | ✅ | `GetAutoDebitChargesQuery` joins payments + EMIs |
| §20.1 B6 | `GET /payments/{paymentId}/refunds` | ✅ | Borrower-scoped via ownership check |
| §20.2 A1–A4 | Webhook inbox endpoints | ✅ | `AdminWebhooksController` |
| §20.2 A6, A7 | Refund list / detail | ✅ | Added to `AdminPaymentsController` |
| §20.2 A8–A11 | Dispute endpoints | ✅ | `AdminDisputesController` |
| §20.2 A12–A14 | Funding ledger endpoints | ✅ | `AdminFundingController` |
| §20.2 A15 | Razorpay settings (diagnostics) | ✅ | `AdminRazorpayController` — secrets redacted, key id masked, webhook fingerprint only |
| §20.2 A16 | Reconciliation lanes catalogue | ✅ | Added to `AdminReconciliationController` |
| §20.3 | Authorization policies | ✅ | New `AdminPolicyNames.{Webhooks,Disputes,Funding,Diagnostics}` registered via `AdminAuthorizationPolicyExtensions.RazorpayCompletion.cs` |
| §21.1 | Phase-03 DTOs | ✅ | `RefundDto`, `DisputeDto`, `AutoDebitChargeDto`, `AutoDebitMandateStatusDto`, `FundingLedgerEntryDto`, `FundingBalanceSnapshotDto`, `RazorpaySettingsDto`, `ReconciliationLaneDto` |
| §21.2 | Application queries / commands | ✅ | `ResumeAutoDebitSetup`, `GetAutoDebitCharges`, `GetAutoDebitMandateStatus`, `GetPaymentRefunds`, `ListRefunds`, `GetRefundById`, `ListDisputes`, `GetDisputeById`, `ListFundingLedger`, `GetFundingBalance`, `RecordFundingTopUp`, `GetRazorpaySettings`, `ListReconciliationLanes` |

### 27.2 ApiClient libraries — DONE ✅

| File | Additions | Status |
|------|----------|--------|
| `IPaymentsApiClient` / `PaymentsApiClient` | `ResumeAutoDebitSetupAsync`, `PauseAutoDebitAsync`, `ResumeAutoDebitAsync`, `GetAutoDebitChargesAsync`, `GetPaymentRefundsAsync` | ✅ |
| `IAdminWebhooksApiClient` / `AdminWebhooksApiClient` | `ListAsync` / `GetAsync` / `RetryAsync` / `ResolveAsync` | ✅ |
| `IAdminDisputesApiClient` / `AdminDisputesApiClient` | `ListAsync` / `GetAsync` / `SubmitEvidenceAsync` / `EscalateAsync` | ✅ |
| `IAdminFundingApiClient` / `AdminFundingApiClient` | `ListAsync` / `RecordTopUpAsync` / `GetBalanceAsync` | ✅ |
| `IAdminRazorpayApiClient` / `AdminRazorpayApiClient` | `GetSettingsAsync` | ✅ |
| `IAdminPaymentsApiClient` (extended) | `ListRefundsAsync` / `GetRefundAsync` / `GetPaymentRefundsAsync` | ✅ |
| `IAdminReconciliationApiClient` (extended) | `ListLanesAsync` | ✅ |
| `AdminApiClientServiceCollectionExtensions` | DI registration for the four new admin clients | ✅ |

### 27.3 Frontend (Blazor) — DONE ✅ (with one explicit deferral)

The full frontend surface for Phase 03 is now in place:

| Screen | Status | Notes |
|--------|--------|-------|
| `AutoDebitStatus.razor` (borrower) | ✅ new | Status card + paginated charge history. Route: `/my-loans/{LoanId}/auto-debit/status`. |
| `AdminWebhookInbox.razor` | ✅ new | Filter by status / event type, retry, resolve. Route: `/admin/webhooks`. |
| `AdminDisputes.razor` | ✅ new | List with status filter, escalate action; submit-evidence wires to existing document upload. Route: `/admin/disputes`. |
| `AdminFundingLedger.razor` (+ `RecordTopUpDialog.razor`) | ✅ new | KPI strip (balance / 30-day sums / runway), paginated ledger, top-up dialog. Route: `/admin/funding-ledger`. |
| `AdminRazorpaySettings.razor` (+ `Field.razor`) | ✅ new | Read-only diagnostics card. Route: `/admin/razorpay-settings`. |
| `AutoDebitSetup.razor` | ✅ modified | Consent checkbox (constant `ConsentVersion = "v1"`); hosted authorisation URL is now opened with `IRazorpayInterop.OpenHostedUrlInNewTabAsync` (preserves the borrower's session in the credit app); `IDisposable` polling loop refreshes mandate status every **5 s** while the mandate is `Created`/`Authenticated`; **"Resume setup" button surfaces after 60 s** of unfinished setup and re-fetches the same Razorpay URL via the existing `ResumeAutoDebitSetupAsync` API to avoid creating duplicate subscriptions. |
| `PayEmi.razor` | ✅ modified | After a synchronous `/verify` failure (modal abandoned mid-flight, transient signature mismatch, 5xx) the page polls `GET /payments/{id}` every 2 s for up to 30 s before navigating to the failed page — the `payment.captured` webhook usually lands within seconds and the user is redirected to the success page instead. The poll loop respects a `CancellationToken` driven from a per-component CTS (the page is now `IDisposable`) so navigating away from the page cancels the API calls and the `Task.Delay` immediately. The poll loop is exposed `internal` so unit tests can assert the budget. |
| `DisbursementStatus.razor` | ✅ modified | New "Last updated by" row (Webhook ⚡ / Polling ⏳) reads `disbursement.Source`; 5 s self-refresh while `Initiated`/`Processing`; failure state now surfaces a "Contact support" CTA (links to `/chatbot`); now `IDisposable` to cancel the poll loop on navigation. |
| `PaymentReceipt.razor` | ✅ modified | New refund section: paginated `RefundDto` list with status icons (✓ Processed / ⏳ Pending / 🔁 Initiated / ⚠️ Failed), ARN number, failure reason, and a "₹X refunded" chip showing the cumulative `Processed` total. Refund history is best-effort — a failure to fetch refunds does not block the receipt from rendering. |
| `AdminDisbursements.razor` | ✅ modified | New SOURCE row in the status card showing **Webhook** (success-tinted ⚡) or **Polling fallback** (warning-tinted ⏳), bound to `disbursement.Source`. |
| `AdminReconciliation.razor` | ✅ modified | New lane filter chip-row above the items grid, populated from `ListLanesAsync`. The dropdown is currently a UI affordance for operators to mentally scope a report; a backend lane-scoped items endpoint is captured as a follow-up. |
| `AdminRefundDrawer.razor` | ⛔ explicitly deferred | The host page (`AdminPayments.razor` payments grid) does not yet exist — the refund admin command, API and `IAdminPaymentsApiClient.ListRefundsAsync` / `GetRefundAsync` are already in place and ready to plug into the future grid. Adding a standalone refund-launching surface without a parent grid is out of Phase 03's MVP scope. |

#### Frontend support code

* **`DisbursementTransferDto.Source`** — new `DisbursementSource` field projected from the domain entity through `PaymentMappings.ToDto`. Round-trips through `GetDisbursementStatusQueryHandler` and `AdminDisbursementsController`.
* **JS interop** — `razorpay-checkout.js` now exposes `openHostedUrlInNewTab(url)` (popup-blocker-aware: falls back to same-tab nav and returns `false` so the caller can react), `prefersReturnTo(url)` and `readReturnTo()` (best-effort `localStorage` round-trip for the auto-debit "resume after returning from Razorpay" flow). The `IRazorpayInterop` C# surface exposes `OpenHostedUrlInNewTabAsync(string?)`, `PrefersReturnToAsync(string?)`, and `ReadReturnToAsync()`; all three swallow `JSException` so private-browsing / SDK-not-loaded environments degrade gracefully. The JS-side helper additionally restricts the URL it will navigate to (https on `razorpay.com` / `rzp.io` and their subdomains) as defence-in-depth against malformed input ever reaching `window.open` / `window.location.href`.

### 27.4 Razorpay JS interop (§22.6) — DONE ✅

The previously deferred `openHostedUrlInNewTab` / `prefersReturnTo` /
`readReturnTo` helpers ship with this PR. Existing usages of
`OpenCheckoutAsync` and `PrintReceiptAsync` are unchanged.

### 27.5 Tests

| Test class | New tests | Status |
|-----------|-----------|--------|
| `RazorpayCompletionHandlerTests` | 24 | ✅ All pass |
| `Phase03FrontendSupportTests` | 7 | ✅ All pass — exercises `DisbursementTransferDto.Source` mapping for both `Webhook` and `Polling`, the not-found path, and **the Phase 03 §22.5 borrower-tenancy enforcement on `GetPaymentRefundsQueryHandler`** (cross-borrower lookup is rejected with the same opaque "not found" error, owned-payment lookup succeeds, admin role bypasses tenancy, missing-payment short-circuits) |
| `RazorpayInteropTests` | 8 | ✅ All pass — covers blank-URL guard, happy path, popup-blocker `JSException` handling, `prefersReturnTo` round-trip, exception swallowing, friendly-error fallback for unavailable SDK, and the new `ReadReturnToAsync` happy/error paths |
| `PayEmiPollingTests` | 6 | ✅ All pass — `PollForCapturedPaymentAsync` returns immediately on `Captured`, returns when status flips to `Failed`, returns `null` when budget exhausted, swallows transient HTTP errors and keeps polling, returns `null` immediately when the supplied `CancellationToken` is already cancelled, and returns `null` when the token cancels mid-`Task.Delay` |

Coverage areas (cumulative):
* `ResumeAutoDebitSetup` — loan-not-found, ownership mismatch, missing mandate, already-active fast-path, unsupported status (`Cancelled` / `Expired` / `Paused`), pending status (`Created` / `Authenticated`) returning the Razorpay short URL, missing subscription-id failure path, and **Razorpay-down behaviour: the upstream exception is logged but the user-facing error is generic, never a raw HTTP message**.
* `RecordFundingTopUp` — zero amount, blank source, future date, idempotent duplicate-reference detection, happy-path persistence.
* `GetFundingBalance` — runway floor calculation, zero-disbursement runway → null, Razorpay-down fallback to ledger snapshot. Rupee values rounded via `MoneyConstants.Round` (AwayFromZero) for consistency with the rest of the lending domain.
* `GetRazorpaySettings` — key-id masking, webhook-secret fingerprint redaction, `unconfigured` fallback for blank secret.
* `ListReconciliationLanes` — three canonical codes (`Payments`, `Disbursements`, `Refunds`).
* `GetAutoDebitCharges` — EMI installment-number resolution, ownership rejection, page-size clamping.
* `GetDisbursementStatus` — `DisbursementSource` round-trips through the mapping (`Webhook` and `Polling`); not-found path.
* `GetPaymentRefunds` — borrower-tenancy enforcement (cross-borrower rejected, owned succeeds, admin bypass, missing-payment short-circuits).
* `RazorpayInterop` — JS interop helpers behave correctly in popup-blocked and SDK-unavailable environments.
* `PayEmi.PollForCapturedPaymentAsync` — full state matrix and cancellation behaviour.

Total backend + UI suite: **2535 passing in `VelocityCredit.UnitTests` + 14 new in `VelocityCredit.Ui.Tests`**. 0 new failures introduced. (Pre-existing UI-test failures in `ChatbotPageTests`, `LoanApplyPageTests`, `MainLayoutAccessibilityTests`, `NavMenuAccessibilityTests` are not related to Phase 03 and were already failing on the parent commit.)

### 27.6 Security notes (Phase 03 §22.5 / WS-5)

* **`GET /api/v1/payments/{paymentId}/refunds`** — `GetPaymentRefundsQueryHandler` now enforces borrower tenancy: a non-admin caller may read refunds only for a payment whose loan they own. Cross-borrower lookups are rejected with the same opaque `Payment not found` error so the endpoint cannot be used as an existence oracle. Admin / SuperAdmin roles bypass the check (used by `AdminPaymentsController`).
* **`POST /api/v1/payments/auto-debit/{loanId}/resume-setup`** — when the upstream Razorpay subscription fetch fails, the handler logs the exception with the subscription id and returns a generic, user-safe failure message (no upstream HTTP body, request id, or vendor message leaks to the client).
* **`razorpayInterop.openHostedUrlInNewTab`** (JS) — restricts navigation targets to `https://*.razorpay.com` and `https://*.rzp.io` before invoking `window.open` / `window.location.href`, as defence-in-depth against an unsafe URL ever reaching this helper from upstream.

### 27.7 Solution build

`dotnet build VelocityCredit.sln` succeeds with **0 errors** across all 13
projects (Domain, Application, Infrastructure, Api, AdminApi, ApiClient,
AdminApiClient, Ui, AdminUi, Web, AdminWeb, Contracts, UnitTests).
