# Razorpay Completion — Part 1 — Overview, Modes & Domain Model

> **Audience:** Developers implementing the Razorpay completion phase
> **Prerequisites:** Phase 1–6 ✅; familiarity with `docs/RAZORPAY_FLOW_AND_GAPS.md`
> **Companion documents:**
> [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) · [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md)
>
> **Status:** ✅ **Domain layer landed** — every entity, enum, value object, and state-machine method described in this document has been implemented in `VelocityCredit.Domain` and `VelocityCredit.Infrastructure.Options`, with full unit-test coverage of state transitions and invariants. Persistence/EF mappings, migrations, command/query handlers, background jobs, API endpoints, and frontend screens follow in [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md), [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md), and [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md).
>
> **Implementation tracker (Phase 01):** see [§9. Phase-01 Delivery Status](#9-phase-01-delivery-status) at the bottom of this document.

---

## Document Index

| # | File | Covers |
|---|------|--------|
| 1 | **01-OVERVIEW_AND_DOMAIN.md** (this file) | Goals, the 17 gaps from the gap document grouped into 8 workstreams, the *Sandbox-first → Live by config* principle, configuration contract, new entities, enums, value objects, state machines |
| 2 | [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) | CQRS commands/queries, validators, `IRazorpayService` extensions, `WebhookDispatcher`, `RazorpaySettlementService` real implementation, background jobs, EF Core configurations, migrations |
| 3 | [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md) | API endpoint matrix, DTO contracts, **borrower Blazor screens** (Pay EMI, Auto-Debit Setup, Auto-Debit Status, Disbursement Status, Receipt), **admin Blazor screens** (Disbursements, Payments, Refunds, Reconciliation, Disputes, Webhook Inbox), JS interop contract, end-to-end sequence diagrams |
| 4 | [04-CROSS_CUTTING_CONCERNS.md](04-CROSS_CUTTING_CONCERNS.md) | Security, reconciliation algorithm, testing strategy (unit, integration, contract, E2E), sandbox→live cutover playbook, observability, performance, implementation order, corner cases |

---

## 1. Executive Summary

### 1.1 What This Phase Delivers

This phase closes every gap in `docs/RAZORPAY_FLOW_AND_GAPS.md` and produces a Razorpay integration that:

1. **Runs end-to-end on Razorpay's sandbox** (Test Mode) — a developer can clone the repo, set five `Razorpay__*` settings, and complete a disbursement → EMI payment → auto-debit charge → reconciliation → refund cycle without external dependencies beyond Razorpay's test plane.
2. **Switches to live by changing configuration only.** No code changes, no migrations, no rebuilds — only `Razorpay:Mode = Live`, the live `KeyId` / `KeySecret` / `WebhookSecret`, and a live `BaseUrl` (or omit it; mode dictates the default).
3. **Covers the full vertical** — every backend feature has a corresponding **borrower screen** and/or **admin screen**, every screen reaches an API, every API drives a CQRS handler, every handler talks to `IRazorpayService` or persists state, and every Razorpay-side event flows back via webhooks.

### 1.2 The Eight Workstreams

The 17 gaps from `RAZORPAY_FLOW_AND_GAPS.md` collapse into eight independently shippable workstreams. They are sequenced top-to-bottom; each builds on the previous.

| # | Workstream | Closes Gaps | Key Backend Outputs | Key Frontend Outputs |
|---|-----------|-------------|---------------------|----------------------|
| **WS-1** | **Razorpay Mode + Config Hardening** | §6.15, §6.10, §6.11 (currency framing) | `RazorpayMode` enum, expanded `RazorpayOptions`, `IRazorpayClock`, IP allow-list middleware, `Razorpay/Mock/` provider for tests | Admin **Razorpay Settings** read-only page (mode, key prefix, webhook health) |
| **WS-2** | **Webhook Event Log + Dispatcher** | §6.5, §6.10 | `WebhookEvent` entity, `WebhookEventRepository`, IP allow-list, signature verify, idempotent dispatch, `IWebhookEventHandler<T>` registry | Admin **Webhook Inbox** screen (paginated list, retry, raw body viewer) |
| **WS-3** | **Subscription / Auto-Debit End-to-End** | §6.1 (subscription.*), §6.3, §6.4 | Handlers for `subscription.authenticated/activated/charged/halted/cancelled/completed/paused/resumed`, `RecurringChargePaymentResolver`, `MandateActivatedDomainEvent`, scheduled mandate-stuck job | Borrower **Auto-Debit Setup** redirect+return, **Auto-Debit Status** screen with charge history; admin **Mandate Audit** page |
| **WS-4** | **Transfer Webhooks Replacing Polling** | §6.1 (transfer.*), §6.8, §6.16 | Handlers for `transfer.processed/failed/reversed`, retry-suffix referenceId, deprecate but keep `DisbursementPollingJob` as a fallback (off by default) | Borrower **Disbursement Status** timeline updates from webhook events; admin **Disbursements** page shows event source (polled vs webhook) |
| **WS-5** | **Refund Eventual Consistency + Partial Refunds** | §6.1 (refund.*), §6.6 | `PaymentStatus.PartiallyRefunded`, handlers for `refund.created/processed/failed`, `RefundReconciler` | Admin **Refund Drawer** (initiate refund, see status, partial refund history); borrower **Payment Detail** shows refund timeline |
| **WS-6** | **Disputes / Chargebacks** | §6.13, §6.1 (dispute.*) | `Dispute` entity, dispute state machine (Open → UnderReview → Won/Lost/Closed), handlers for `payment.dispute.created/won/lost/closed`, evidence upload | Admin **Disputes Queue** + **Dispute Detail** with evidence upload; borrower notification only |
| **WS-7** | **Real Razorpay Settlements + Reconciliation 2.0** | §6.2, §6.14 | `RazorpaySettlementsApiClient`, daily settlement-fetch job, expanded `ReconciliationEngine` with separate lanes for one-time payments vs subscription invoices vs refunds | Admin **Reconciliation** screen gains *lane selector*, *settlement list*, *upload CSV fallback*, *resolve dispute* drawer |
| **WS-8** | **Funding-Source Ledger + Compliance Hardening** | §6.7, §6.12, §6.17 | `MerchantFundingLedger` entity, balance pre-check, DPDP consent log, per-product mandate cap | Admin **Funding Ledger** screen (top-ups, projected runway); borrower **Auto-Debit Setup** consent checkbox |

### 1.3 What This Phase Does NOT Include

- ❌ Replacing Razorpay with another PSP (Cashfree, PayU, Stripe).
- ❌ Multi-currency loans (USD, AED). The currency abstraction is added but only `INR` is wired.
- ❌ International/cross-border payouts (Razorpay International Payouts).
- ❌ Borrower-initiated refund self-service. Refunds remain admin-only.
- ❌ Reorganising existing Phase 3 entities (`Payment`, `DisbursementTransfer`, `AutoDebitMandate`); we extend them, not rewrite them.
- ❌ A bespoke admin notification UI for webhook errors — we reuse the existing `Notification` infrastructure.

### 1.4 Dependencies on Earlier Phases

| Dependency | Phase | What We Reuse |
|-----------|-------|---------------|
| `Payment`, `PaymentStatusHistory`, `DisbursementTransfer`, `AutoDebitMandate` | Phase 3 | Extend with new statuses, FKs, and audit fields |
| `IRazorpayService`, `RazorpayService`, `RazorpayOptions` | Phase 3 | Extend interface; do not rewrite |
| `ProcessWebhookCommandHandler` | Phase 3 | Refactor into a thin façade over `WebhookDispatcher` |
| `ReconciliationEngine`, `IRazorpaySettlementService` | Phase 5 | Replace stub with real implementation; expand lanes |
| `AdminAuditLog` | Phase 5 | Audit every refund, mandate change, dispute action |
| `INotificationSender` | Phase 3 | Borrower / admin notifications for terminal events |
| `IUnitOfWork`, `BaseCommandHandler`, `Result<T>` | Phase 1/2 | Standard CQRS plumbing |
| `MudBlazor` + `RazorpayInterop` JS | Phase 3 | Extend for new screens |
| `IPaymentsApiClient`, `IAdminPaymentsApiClient` | Phase 3/5 | Extend with new endpoints |

### 1.5 Total Artefact Inventory

| Layer | New | Modified |
|-------|-----|----------|
| Domain Entities | 4 (`WebhookEvent`, `Refund`, `Dispute`, `MerchantFundingLedger`) | 4 (`Payment`, `DisbursementTransfer`, `AutoDebitMandate`, `RazorpayOptions`) |
| Enums | 5 (`RazorpayMode`, `WebhookEventStatus`, `RefundStatus`, `DisputeStatus`, `FundingDirection`) | 1 (`PaymentStatus` — add `PartiallyRefunded`) |
| Value Objects | 1 (`RazorpayEventEnvelope`) | 0 |
| CQRS Commands | 18 | 4 |
| CQRS Queries | 11 | 0 |
| API Endpoints (Borrower) | 4 | 2 |
| API Endpoints (Admin) | 17 | 3 |
| Borrower Frontend Screens | 1 new (`/auto-debit/{loanId}/status`) | 4 modified (PayEmi, AutoDebitSetup, DisbursementStatus, PaymentDetail) |
| Admin Frontend Screens | 5 new (`Webhook Inbox`, `Disputes Queue`, `Dispute Detail`, `Funding Ledger`, `Razorpay Settings`) | 3 modified (`AdminDisbursements`, `AdminReconciliation`, `AdminPayments`) |
| Background Jobs | 4 (`SettlementImportJob`, `MandateStuckJob`, `RefundReconcileJob`, `DisputeFollowUpJob`) | 1 (`DisbursementPollingJob` becomes opt-in fallback) |
| EF Configurations | 4 | 4 |
| Migrations | 2 (one for entity additions, one for `Payment` enum extension) | 0 |
| Razorpay Webhook Handlers (server-side) | 13 | 3 |

### 1.6 Existing Patterns to Follow

| Pattern | Existing Example | Razorpay Phase Usage |
|---------|-----------------|---------------------|
| Factory method + state machine | `Payment.MarkAsCaptured(...)` | `Refund.MarkProcessed(...)`, `Dispute.MarkWon(...)`, `WebhookEvent.MarkProcessed(...)` |
| AuditLogEntity (append-only) | `PaymentStatusHistory` | `WebhookEvent` retains all attempts; `Refund` keeps a `RefundStatusHistory` row per transition |
| `Result<T>` returned from handlers | `CreatePaymentOrderCommandHandler` | All new commands |
| HMAC-SHA256 verification | `RazorpayService.VerifyWebhookSignature` | Reused unchanged inside dispatcher |
| Razor Blazor + MudBlazor + JS interop | `PayEmi.razor` + `RazorpayInterop.cs` | New admin screens, plus an enriched JS interop for hosted-mandate redirect-and-return |
| OpenTelemetry counters | `PaymentMetrics` | Extend with `webhook.events.received/processed/failed`, `refund.*`, `mandate.*`, `dispute.*` |

---

## 2. The Sandbox-First Principle

> **Goal:** Anyone — a new developer, CI, the demo environment — can run the full vertical (borrower app + admin app + API + AdminApi + AppHost) end-to-end against Razorpay's Test Mode, with **zero code changes** to flip to Live.

### 2.1 The Three Razorpay Operating Modes

| Mode | When | Endpoints | Money | Webhooks |
|------|------|-----------|-------|----------|
| **Mock** | Unit tests, offline development, demos without internet | None — in-process `IRazorpayService` test double | Simulated | Replayed from fixture files |
| **Sandbox** (Test) | Local dev, CI integration tests, staging | `https://api.razorpay.com/v1/` with test keys (`rzp_test_*`) | Test cards / test UPI VPAs (e.g. `success@razorpay`, `failure@razorpay`) | Razorpay Dashboard's webhook test sender, ngrok-tunnelled URL |
| **Live** | Production | Same `https://api.razorpay.com/v1/` with live keys (`rzp_live_*`) | Real | Razorpay live webhook deliveries |

### 2.2 The Single Configuration Switch

Adding a `Mode` property to `RazorpayOptions` is the **only** thing that changes behaviour between Sandbox and Live. Every other concern (URL, keys, webhook secret, allow-list, polling fallback) is read from the same options.

```jsonc
// appsettings.json (committed; sandbox-friendly defaults)
{
  "Razorpay": {
    "Mode": "Sandbox",                       // Mock | Sandbox | Live
    "KeyId": "",                             // injected via env / secret store
    "KeySecret": "",
    "WebhookSecret": "",
    "BaseUrl": "",                           // empty → resolved from Mode
    "DefaultSubscriptionPlanId": "",
    "WebhookIpAllowList": [],                // empty in Sandbox; populated in Live
    "EnableDisbursementPollingFallback": true,
    "Reconciliation": {
      "AutoFetchSettlements": false,         // off in Sandbox; on in Live
      "SettlementFetchCron": "0 4 * * *"
    }
  }
}
```

Production overrides (Azure App Configuration / Key Vault references) only touch the four sensitive fields plus `Mode`:

```
Razorpay__Mode = Live
Razorpay__KeyId = @Microsoft.KeyVault(...)
Razorpay__KeySecret = @Microsoft.KeyVault(...)
Razorpay__WebhookSecret = @Microsoft.KeyVault(...)
Razorpay__DefaultSubscriptionPlanId = plan_LivePlanID
```

### 2.3 Mode-Driven Behaviour

| Concern | Mock | Sandbox | Live |
|---------|------|---------|------|
| `IRazorpayService` implementation | `MockRazorpayService` (in-memory) | `RazorpayService` → test API | `RazorpayService` → live API |
| `BaseUrl` default | n/a | `https://api.razorpay.com/v1/` | `https://api.razorpay.com/v1/` |
| Key prefix validator | not enforced | must start `rzp_test_` (warn if `rzp_live_`) | must start `rzp_live_` (refuse to start otherwise) |
| Webhook IP allow-list | bypassed | optional (empty allowed) | **required**; startup fails if empty |
| `EnableDisbursementPollingFallback` | n/a | default `true` (helpful in CI without webhook tunnel) | default `false` (webhook is source of truth) |
| `Reconciliation.AutoFetchSettlements` | off | off (manual CSV) | on (daily) |
| Logging redaction | no PII | mask card last 4, mask account number | full redaction; sample only 1% of payment bodies |
| `IPaymentsApiClient` retry policy | no retries | 3× exponential | 5× exponential + circuit breaker |
| Health-check ping | skipped | every 5 min | every 1 min |

### 2.4 Boot-Time Validators

`RazorpayOptionsValidator : IValidateOptions<RazorpayOptions>` runs at startup and **fails fast** if a misconfiguration is detected. This is the contract that gives the operator confidence that *only* changing config can move from Sandbox to Live.

| Rule | Mock | Sandbox | Live |
|------|------|---------|------|
| `KeyId` present | optional | required | required & starts with `rzp_live_` |
| `KeySecret` present | optional | required | required |
| `WebhookSecret` present | optional | required | required |
| `WebhookIpAllowList` non-empty | optional | optional | required |
| `DefaultSubscriptionPlanId` present | optional | required if any auto-debit feature flag is on | required |
| Test-key fingerprint vs Live-mode mismatch | n/a | warn | fail to start |

---

## 3. Domain Model — New Entities

All new entities live in `VelocityCredit.Domain/Entities/Payments/` (or `/Admin/` for `WebhookEvent` and `MerchantFundingLedger`). All inherit from `BaseEntity` (`VelocityCredit.Domain/Common/BaseEntity.cs`), which already provides the `Id`, audit fields (`CreatedAtUtc`/`CreatedBy`/`ModifiedAtUtc`/`ModifiedBy`), soft-delete fields (`IsDeleted`/`DeletedAtUtc`/`DeletedBy`), and the SQL Server `RowVersion` concurrency token via `[Timestamp]`. Append-only entities (e.g. `WebhookEvent`) keep the soft-delete columns but configure their EF mapping to never expose deletes through the standard repository.

### 3.1 `WebhookEvent` (new — append-only, no soft-delete)

| Field | Type | Notes |
|-------|------|-------|
| `Id` | `Guid` | PK |
| `RazorpayEventId` | `string` | Unique; extracted from the verified webhook JSON body's top-level `id` field (Razorpay does not send the event ID as a header — only `X-Razorpay-Signature`). Unique index. |
| `EventType` | `string` | e.g. `payment.captured`, `subscription.charged` |
| `AccountId` | `string?` | `account_id` field from envelope |
| `RawBody` | `string` | Verified raw JSON; max 64 KB |
| `Signature` | `string` | The header value we verified |
| `ReceivedAt` | `DateTime` | UTC |
| `ProcessedAt` | `DateTime?` | Null until handler completes |
| `Status` | `WebhookEventStatus` | `Received → Dispatched → Processed | Failed | Skipped` |
| `AttemptCount` | `int` | Incremented per processing attempt |
| `LastError` | `string?` | Truncated stack trace from last failed dispatch |
| `RelatedEntityType` | `string?` | e.g. `Payment`, `Mandate`, `Refund`, `Transfer`, `Dispute` |
| `RelatedEntityId` | `Guid?` | FK to whichever domain row this event mutated |

**Invariants:**
- `RazorpayEventId` is unique → second arrival of the same event is acknowledged with HTTP 200 *and* skipped.
- Status transitions are strictly forward except `Failed → Dispatched` (manual retry from admin Webhook Inbox).
- Append-only: rows are never deleted; old rows are archived after 13 months.

### 3.2 `Refund` (new)

> Today refunds are stored as a flag on `Payment` (`Payment.RefundedAmount`). That cannot represent multiple partial refunds nor a refund that is *pending* at Razorpay. We promote refunds to a first-class entity.

| Field | Type | Notes |
|-------|------|-------|
| `Id` | `Guid` | PK |
| `PaymentId` | `Guid` | FK → `Payment`; cascade restricted |
| `RazorpayRefundId` | `string?` | Populated after Razorpay accepts the request |
| `Amount` | `decimal` | Positive; ≤ `Payment.Amount - Σ(prior refunds)` |
| `Currency` | `string` | Inherits from `Payment` |
| `Reason` | `string` | Free text from admin (max 512) |
| `Status` | `RefundStatus` | `Initiated → Pending → Processed | Failed` |
| `InitiatedBy` | `Guid` | Admin user ID |
| `InitiatedAt` | `DateTime` | UTC |
| `ProcessedAt` | `DateTime?` | From `refund.processed` webhook |
| `FailureReason` | `string?` | From `refund.failed` webhook |
| `ArnNumber` | `string?` | Bank ARN, when issued |
| `RowVersion` | `byte[]` | Concurrency |

**Side-effect rules:**
- When sum of `Processed` refunds reaches `Payment.Amount` → `Payment.Status = Refunded` and the corresponding `EMI` is reversed (`Emi.Status = Pending` and `Loan.OutstandingAmount` re-credited).
- When sum is positive but less than `Payment.Amount` → `Payment.Status = PartiallyRefunded`; EMI is not reversed but a `PaymentStatusHistory` row is added.

### 3.3 `Dispute` (new)

| Field | Type | Notes |
|-------|------|-------|
| `Id` | `Guid` | PK |
| `PaymentId` | `Guid` | FK → `Payment` |
| `RazorpayDisputeId` | `string` | Unique |
| `Amount` | `decimal` | The disputed amount |
| `Reason` | `string` | Razorpay-supplied reason code |
| `Status` | `DisputeStatus` | `Open → UnderReview → Won | Lost | Closed` |
| `RaisedAt` | `DateTime` | UTC |
| `RespondBy` | `DateTime?` | Razorpay deadline |
| `EvidenceDocumentId` | `Guid?` | FK to `Document` (existing entity from Phase 2) |
| `EvidenceSubmittedAt` | `DateTime?` | |
| `Resolution` | `string?` | Razorpay's final note |
| `RowVersion` | `byte[]` | |

### 3.4 `MerchantFundingLedger` (new)

| Field | Type | Notes |
|-------|------|-------|
| `Id` | `Guid` | PK |
| `OccurredAt` | `DateTime` | UTC |
| `Direction` | `FundingDirection` | `TopUp` (Velocity bank → Razorpay) or `Disbursement` (Razorpay → borrower) |
| `Amount` | `decimal` | INR |
| `BalanceAfter` | `decimal?` | Optional; populated when known from Razorpay's balance API |
| `Source` | `string` | `RazorpayBalanceApi`, `BankStatementImport`, `ManualAdjustment` |
| `ReferenceId` | `string?` | UTR / TRN |
| `RelatedDisbursementTransferId` | `Guid?` | FK when `Direction = Disbursement` |
| `Notes` | `string?` | |
| `CreatedBy` | `Guid?` | Admin user (for manual entries) |

---

## 4. Domain Model — Modified Entities

### 4.1 `Payment` (modified)

- Add `Refunds` navigation collection (`ICollection<Refund>`).
- Add `Disputes` navigation (rare but possible).
- Add domain method `RegisterRefund(Refund)` that recalculates `Status` between `Captured`, `PartiallyRefunded`, and `Refunded`. Idempotent and safe to call multiple times for the same refund.
- Add domain method `CreateRefund(amount, reason, initiatedBy, initiatedAt)` that allocates a new `Refund` row, validates that the requested amount fits within the un-refunded balance (counting both already-processed *and* still-pending refunds), and attaches it to the navigation collection.
- Add a computed read-only property `TotalRefundedAmount => Refunds.Where(r => r.Status == Processed).Sum(r => r.Amount)`. This is the new source-of-truth.
- ⚠️ The legacy `RefundAmount` (singular) column on `Payment` is **preserved** for one more cycle: Phase-01 only adds `TotalRefundedAmount` alongside it, and `RegisterRefund` keeps the legacy column in sync as a mirror so existing handlers / mappings / DTOs are not disturbed mid-flight. The migration that back-fills via a SQL script that creates one `Refund` row per existing non-zero `RefundAmount` and then drops the column lives in Phase 02 (§16) — `01-OVERVIEW_AND_DOMAIN` is intentionally kept domain-only.

### 4.2 `DisbursementTransfer` (modified)

- Add `Source` enum: `Webhook | Polling` to track how we last synced status.
- Add `LastWebhookEventId` (FK → `WebhookEvent`).
- Add `RetrySuffix` (int) used to build a unique Razorpay `referenceId` per attempt: `VCD-{loanId}-{retrySuffix}` (closes §6.16).

### 4.3 `AutoDebitMandate` (modified)

- Add `LastChargedAt`, `LastChargeAmount`, `TotalChargedCount`.
- Add `MaxAmountOverride` (nullable decimal) so per-product limits override the default 1.5× EMI (closes §6.17).
- Add `ConsentDocumentId` (FK → `Document`) capturing the borrower's e-mandate consent at setup time (closes §6.12).
- Existing methods `Authenticate`, `Activate`, `Pause`, `Resume`, `Cancel`, `Expire` (defined on `AutoDebitMandate`) are now invoked from new webhook handlers (§11 of Part 2).

### 4.4 `RazorpayOptions` (modified)

```csharp
public sealed class RazorpayOptions
{
    public const string SectionName = "Razorpay";
    public RazorpayMode Mode { get; set; } = RazorpayMode.Sandbox;
    public string KeyId { get; set; } = "";
    public string KeySecret { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string DefaultSubscriptionPlanId { get; set; } = "";
    public string[] WebhookIpAllowList { get; set; } = Array.Empty<string>();
    public bool EnableDisbursementPollingFallback { get; set; } = true;
    public ReconciliationOptions Reconciliation { get; set; } = new();
}
```

### 4.5 `PaymentStatus` enum (modified)

Add `PartiallyRefunded`. The state machine becomes:

```
Initiated → Processing → Captured → PartiallyRefunded → Refunded
                              ↓
                           Failed
```

`PartiallyRefunded → Captured` is **not** allowed (refunds never reverse).

---

## 5. New Enums

```csharp
public enum RazorpayMode { Mock, Sandbox, Live }

public enum WebhookEventStatus { Received, Dispatched, Processed, Failed, Skipped }

public enum RefundStatus { Initiated, Pending, Processed, Failed }

public enum DisputeStatus { Open, UnderReview, Won, Lost, Closed }

public enum FundingDirection { TopUp, Disbursement, Adjustment }
```

---

## 6. State Machines

### 6.1 `WebhookEvent`

```
Received → Dispatched → Processed
              │
              ├──→ Failed   (handler threw; admin can retry)
              └──→ Skipped  (duplicate event ID, or no handler registered)

Failed → Dispatched (manual retry from admin UI)
Failed → Skipped    (manual mark-as-handled)
```

### 6.2 `Refund`

```
Initiated → Pending → Processed
    │           │
    └───────────┴──→ Failed
```

### 6.3 `Dispute`

```
Open → UnderReview → Won
   │                Lost
   └───────────────→ Closed   (no evidence required, e.g. fraud chargeback closed by issuer)
```

### 6.4 `AutoDebitMandate` — Active

```
Created → Authenticated → Active → (Paused ⇄ Active) → Cancelled
                                                     ↘ Expired
```

This was already defined in Phase 3 but was unreachable (gap §6.3). Workstream WS-3 actually invokes these transitions.

---

## 7. Concurrency, Idempotency, and Race Conditions

| Hazard | Mitigation |
|--------|-----------|
| Razorpay redelivers the same event | `WebhookEvent.RazorpayEventId` is unique-indexed; on SQL Server we attempt the insert and treat duplicate-key `DbUpdateException` (constraint `IX_WebhookEvents_RazorpayEventId`) as "already recorded" — return 200 and skip. |
| Two admins click "Refund" simultaneously | `Payment.RowVersion` optimistic concurrency on the parent; the second submit returns 409 |
| Payment captured webhook arrives **before** the synchronous `/verify` call completes | Webhook handler checks current status; both paths converge on `MarkAsCaptured` which is idempotent (already implemented) |
| Subscription charge webhook arrives before mandate is `Active` | Charge handler treats this as a state-machine fault: log + park the event (`Failed`) for manual review (do not silently drop) |
| Two borrowers post the same `IdempotencyKey` for `CreatePaymentOrder` | Not a real risk for one-time EMI/foreclosure payments — `IdempotencyKey` is server-computed deterministically (`vc-emi-{LoanId}-{EmiId}` / `vc-foreclosure-{LoanId}`) and inherits the borrower scoping from `LoanId`. New auto-debit charges (created from `subscription.charged`) use a server-side receipt format `AD:{mandateId}:{installmentNumber}` to avoid colliding with one-time-payment receipts. |
| Admin refunds a payment that was already partially refunded | `Refund.Amount` validation: `≤ Payment.Amount - Σ(processed + pending refunds)` |
| Disbursement retried while polling job is mid-flight | Polling job uses `WHERE Status = Processing` and `RowVersion`; retry resets to `Initiated` so the polling row stops being eligible |
| Settlement CSV imported twice | `RazorpaySettlementEntry.Id` (Razorpay's settlement ID) unique-indexed in the new table |

---

## 8. Glossary (For Anyone New to Razorpay)

| Term | Meaning |
|------|---------|
| **Order** | Razorpay's intent-to-pay record. Created server-side; consumed by Checkout. |
| **Payment** | A captured charge on an Order. |
| **Transfer** | A payout from your Razorpay balance to a beneficiary bank account (used for disbursement). |
| **Subscription** | A recurring billing schedule against a Plan. Charges produce `Payment` records when the borrower's mandate is debited. |
| **Mandate** | The borrower's authorisation to debit (UPI Autopay or NACH). In Razorpay's API it is implicit in the Subscription. |
| **Settlement** | A bulk credit from Razorpay into your bank account, aggregating many payments minus fees minus refunds. |
| **UTR** | Unique Transaction Reference issued by NPCI/RBI for an interbank transfer. |
| **ARN** | Acquirer Reference Number issued by the network for a refund. |
| **Dispute / Chargeback** | A customer-initiated reversal raised through their issuer. |
| **Sandbox / Test Mode** | Razorpay's parallel API surface using `rzp_test_*` keys; no real money moves. |

---

## 9. Phase-01 Delivery Status

Tracker for the implementation that landed under this document. Phase 02 (`02-APPLICATION_AND_INFRASTRUCTURE.md`) picks up persistence, EF mappings, migrations, command/query handlers, services, and background jobs.

### 9.1 Files added

| Layer | Path | Purpose |
|-------|------|---------|
| Domain — enums | `src/VelocityCredit.Domain/Enums/RazorpayMode.cs` | §2, §5 |
| Domain — enums | `src/VelocityCredit.Domain/Enums/WebhookEventStatus.cs` | §5, §6.1 |
| Domain — enums | `src/VelocityCredit.Domain/Enums/RefundStatus.cs` | §5, §6.2 |
| Domain — enums | `src/VelocityCredit.Domain/Enums/DisputeStatus.cs` | §5, §6.3 |
| Domain — enums | `src/VelocityCredit.Domain/Enums/FundingDirection.cs` | §3.4, §5 |
| Domain — enums | `src/VelocityCredit.Domain/Enums/DisbursementSource.cs` | §4.2 (closes §6.16) |
| Domain — entities | `src/VelocityCredit.Domain/Entities/Admin/WebhookEvent.cs` | §3.1, §6.1 |
| Domain — entities | `src/VelocityCredit.Domain/Entities/Payments/Refund.cs` | §3.2, §6.2 |
| Domain — entities | `src/VelocityCredit.Domain/Entities/Payments/Dispute.cs` | §3.3, §6.3 |
| Domain — entities | `src/VelocityCredit.Domain/Entities/Admin/MerchantFundingLedger.cs` | §3.4 |
| Domain — value object | `src/VelocityCredit.Domain/ValueObjects/RazorpayEventEnvelope.cs` | §1.5 |
| Infrastructure — options | `src/VelocityCredit.Infrastructure/Options/RazorpayReconciliationOptions.cs` | §4.4 (nested options) |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Payments/RefundTests.cs` | covers §6.2 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Payments/DisputeTests.cs` | covers §6.3 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Payments/PaymentRefundCollectionTests.cs` | covers Payment §4.1 + §4.5 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Payments/DisbursementTransferRazorpayCompletionTests.cs` | covers §4.2 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Payments/AutoDebitMandateRazorpayCompletionTests.cs` | covers §4.3 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Admin/WebhookEventTests.cs` | covers §6.1 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/Entities/Admin/MerchantFundingLedgerTests.cs` | covers §3.4 |
| Tests | `tests/VelocityCredit.UnitTests/Domain/ValueObjects/RazorpayEventEnvelopeTests.cs` | covers §1.5 |

### 9.2 Files modified

| Path | Change |
|------|--------|
| `src/VelocityCredit.Domain/Enums/PaymentStatus.cs` | Added `PartiallyRefunded` (§4.5). |
| `src/VelocityCredit.Domain/Entities/Payments/Payment.cs` | Added `Refunds`, `Disputes` navs, `TotalRefundedAmount` computed property, `CreateRefund`, `RegisterRefund`. Allowed `PartiallyRefunded` in `Refund`/`SetReconciliation` transitions. |
| `src/VelocityCredit.Domain/Entities/Payments/DisbursementTransfer.cs` | Added `Source`, `LastWebhookEventId`, `RetrySuffix`, `BuildReferenceId`, `RecordWebhookSync`, `RecordPollingSync`. `IncrementRetry` now bumps `RetrySuffix`. |
| `src/VelocityCredit.Domain/Entities/Payments/AutoDebitMandate.cs` | Added `MaxAmountOverride`, `EffectiveMaxAmount`, `ConsentDocumentId`, `LastChargedAt`, `LastChargeAmount`, `TotalChargedCount`, `RecordCharge`. |
| `src/VelocityCredit.Infrastructure/Options/RazorpayOptions.cs` | Added `Mode`, `WebhookIpAllowList`, `EnableDisbursementPollingFallback`, nested `Reconciliation` (`RazorpayReconciliationOptions`). |

### 9.3 Test results

Running the unit-test project after this phase landed:

```
Passed!  - Failed: 0, Passed: 2311, Skipped: 1, Total: 2312
```

Approximately 120 of those tests are new and exercise every state-machine transition, every invariant, every illegal-from-state path, and the idempotency contract on `RegisterRefund`, `WebhookEvent.MarkSkipped`, `Refund.MarkProcessed`, `Dispute.Close`, and `AutoDebitMandate.RecordCharge`.

### 9.4 Deliberately deferred to Phase 02

- EF Core configurations for `WebhookEvent`, `Refund`, `Dispute`, and `MerchantFundingLedger`, plus updates to `PaymentConfiguration` to map the new `Refunds` / `Disputes` navigations.
- Migration #1 (entity additions) and migration #2 (`PaymentStatus.PartiallyRefunded` + back-fill of legacy `RefundAmount` into `Refund` rows, then drop the column).
- `IValidateOptions<RazorpayOptions>` boot-time validator that enforces mode-specific key prefixes (`rzp_test_*` for Sandbox, `rzp_live_*` for Live) and a non-empty `WebhookIpAllowList` in Live.

---

> Continue to [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) for the CQRS handlers, services, jobs, EF configurations, and migrations that implement the model defined here.
