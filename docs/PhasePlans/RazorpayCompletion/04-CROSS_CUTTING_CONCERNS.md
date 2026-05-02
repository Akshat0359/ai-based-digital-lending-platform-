# Razorpay Completion — Part 4 — Cross-Cutting Concerns

> **Audience:** Developers implementing the Razorpay completion phase
> **Prerequisites:** Read Parts 1–3 first
> **Companion documents:**
> [01-OVERVIEW_AND_DOMAIN.md](01-OVERVIEW_AND_DOMAIN.md) · [02-APPLICATION_AND_INFRASTRUCTURE.md](02-APPLICATION_AND_INFRASTRUCTURE.md) · [03-API_AND_FRONTEND.md](03-API_AND_FRONTEND.md)

---

## 27. Security

### 27.1 Secrets Handling

| Layer | Mechanism |
|-------|-----------|
| Sandbox keys | Stored in **User Secrets** (`dotnet user-secrets set Razorpay:KeyId rzp_test_...`). Never committed. The `appsettings.json` file holds empty strings. |
| Live keys | Stored in **Azure Key Vault** and projected via Key Vault references in App Configuration. The container only ever sees env-vars. |
| Webhook secret | Same as keys; rotated annually. The fingerprint shown on `AdminRazorpaySettings.razor` lets ops verify the deployed instance has the expected secret without revealing it. |
| Logs | Serilog destructuring policy strips `KeySecret`, `WebhookSecret`, `Authorization` headers, and any Razorpay payload property whose name is `card`, `vpa`, `bank_account`. |
| In-DB | Only `KeyId` (public-ish) and Razorpay IDs are persisted. We never store `KeySecret` in the database. |

### 27.2 Webhook Endpoint Hardening

| Threat | Mitigation |
|--------|-----------|
| Forged webhook | HMAC-SHA256 with constant-time compare (existing) |
| Replay of a captured live event | `WebhookEvent.RazorpayEventId` unique index → second attempt is `Skipped` |
| Spoofed source IP | In **Live**, `WebhookIpAllowList` middleware rejects non-Razorpay IPs (Razorpay publishes a static list); failure returns 403 *before* HMAC verification |
| Body-tampering DoS | `Request.Body` is read into a 64 KB-bounded buffer; oversized requests are rejected with 413 |
| Slowloris | API gateway already enforces request timeout (10 s) |

### 27.3 PII / DPDP

- The new `AutoDebitMandate.ConsentDocumentId` points to a generated PDF that records the borrower's exact consent text + version + timestamp. This is the legal artefact for a DPDP audit.
- `Refund.Reason` and `Dispute.Resolution` are free-text but capped at 512 chars and never shown on a borrower-facing page (admin-only).
- Razorpay receives borrower name, email, phone for `CreateCustomerAsync`. No address, PAN, Aadhaar, or financial data is sent.

### 27.4 Authorization Model

- All new admin endpoints sit behind ABAC policies registered in `AdminAuthorizationPolicyExtensions` (Phase 5 pattern). Policy names follow the existing `Admin.<Area>.<Action>` convention exposed by the nested classes inside `AdminPolicyNames` (e.g. `AdminPolicyNames.Webhooks.View == "Admin.Webhooks.View"`).
- `Admin.Webhooks.Resolve` and `Admin.Disputes.Escalate` require the `Administrator` role (cannot be delegated to `FinanceOps`) because both override system state.
- `Refund` actions require both an authenticated admin and the existing 4-eyes dual-approval policy if `amount > ₹50,000` (existing policy reused, not changed).

### 27.5 Receipt Format

`Payment.Receipt` is unique-indexed (`IX_Payments_Receipt`) and carries the same value as the upstream `IdempotencyKey`. All receipts are computed **server-side** — the client never supplies a receipt — so cross-borrower collisions are structurally impossible.

| Receipt format | Origin | Source |
|----------------|--------|--------|
| `vc-emi-{loanId}-{emiId}` | EMI payment (existing) | `CreatePaymentOrderCommand.IdempotencyKey` |
| `vc-foreclosure-{loanId}` | Foreclosure (existing) | `InitiateForeclosureCommand.IdempotencyKey` |
| `AD:{mandateId}:{installmentNumber}` | Auto-debit charge (new — WS-3) | `IRecurringChargePaymentResolver` |

The auto-debit format is introduced for `subscription.charged` recurrence so that recurring-charge `Payment` rows do not collide with one-time-payment receipts (`mandateId` is loan-scoped via the `AutoDebitMandate.LoanId` FK; `installmentNumber` is unique within a loan).

### 27.6 Rate Limiting

- Borrower payment endpoints stay on the existing per-user rate limit (Phase 1).
- New admin endpoints use the existing per-admin token bucket; webhook intake is uncapped (Razorpay manages delivery cadence).

---

## 28. Reconciliation Algorithm (Detail)

For each lane, the engine applies the following matching algorithm:

1. **Build the DB index:** group by `RazorpayPaymentId | RazorpayRefundId` for the period.
2. **Build the bank index:** group settlement entries by the same key.
3. **Match exact:** equal key + equal amount → `Status = Matched`.
4. **Amount mismatch:** equal key, different amount → `Status = AmountMismatch`. Compute delta and emit a `ReconciliationItem` flagging it as either *fee discrepancy* (if delta = expected fee schedule) or *real* mismatch.
5. **Only in DB:** payment marked `Captured` in DB but absent from Razorpay settlements **for the period** → `Status = OnlyInDb`. (This often means the payment is still pending settlement; engine cross-checks the next day's settlement before marking final.)
6. **Only in Bank:** settlement entry without a DB match → `Status = OnlyInBank`. This is rare and indicates a missed webhook; admin is prompted to re-fetch the related event.

The **Disputes** lane is run separately: every settlement adjustment with `type = chargeback` must correspond to an `Open` or `Lost` dispute in DB.

---

## 29. Testing Strategy

The phrase *"works in Sandbox; only config flips it to Live"* is only credible if the test pyramid covers each mode.

### 29.1 Unit Tests (Mock Mode)

| Project | Coverage |
|---------|----------|
| `tests/VelocityCredit.Domain.Tests` | All new state-machine transitions on `Refund`, `Dispute`, `WebhookEvent`, `AutoDebitMandate` (already partially covered) |
| `tests/VelocityCredit.Application.Tests` | Each new CQRS handler with `MockRazorpayService` and an in-memory `IUnitOfWork` |
| `tests/VelocityCredit.Application.Tests/Webhooks` | Each `IWebhookEventHandler` with a fixture envelope (one per event type) |
| `tests/VelocityCredit.Infrastructure.Tests` | `RazorpayOptionsValidator` with parametrised `[Theory]` rows for every Mode × {valid, invalid keys, missing IP list, mismatched key prefix} |

Coverage target: **≥ 90%** of all new application + domain code.

### 29.2 Integration Tests (Sandbox Mode)

A new `tests/VelocityCredit.Razorpay.IntegrationTests` project (xUnit + Testcontainers + WireMock).

- **Hermetic:** WireMock stands in for Razorpay's HTTP API, replaying canned response fixtures for `orders`, `payments`, `refunds`, `transfers`, `subscriptions`, `disputes`, `settlements`. Fixtures are taken from real Sandbox responses with PII redacted.
- **Webhook ingestion:** test sends recorded webhook payloads (with valid HMAC computed from a test webhook secret) to `/api/v1/payments/webhook` and asserts entity transitions.
- **Mode matrix:** every test runs once with `Mode = Mock` and once with `Mode = Sandbox` (against WireMock). Failures in one mode block the build.

CI optionally has a *nightly* job that runs against the **real Razorpay sandbox** using sandbox keys stored in GitHub Actions secrets (`RAZORPAY_TEST_KEY_ID` etc.). This catches schema drift the moment Razorpay changes their API.

### 29.3 Frontend End-to-End Tests (Playwright)

Add scenarios to the existing Playwright suite under `tests/VelocityCredit.E2E`:

| Scenario | Mode | Asserts |
|----------|------|---------|
| Borrower pays an EMI via Razorpay test card | Sandbox | Receipt shown, `Payment.Status == Captured`, EMI marked paid |
| Borrower sets up auto-debit | Sandbox (mocked hosted page) | Mandate Active after webhook simulation |
| Admin issues partial refund | Mock | Payment becomes `PartiallyRefunded`, refund history shows Pending → Processed |
| Admin retries a failed webhook | Mock | Webhook row transitions Failed → Processed |
| Disbursement transitions via webhook | Sandbox (WireMock) | Timeline updates within 5 s; UTR appears |

Playwright runs against a containerised AppHost so the entire vertical (Web + AdminWeb + Api + AdminApi + DB) is exercised.

### 29.4 Contract Tests

For each `IWebhookEventHandler`, a JSON fixture in `tests/Fixtures/RazorpayWebhooks/` documents the expected envelope shape. A schema-validation test fails the build if Razorpay's documented payload structure changes (we re-fetch the schemas weekly via a dependabot-style script).

### 29.5 Load Testing

A k6 script in `tests/Load/razorpay-webhook.js` floods the webhook endpoint with 1,000 events in 60 s, asserting:

- 99p latency < 200 ms.
- Zero events dropped (count of `WebhookEvent` rows = 1,000).
- DB connection-pool exhaustion alarm not triggered.

### 29.6 Data-Migration Test

A dedicated test seeds a database with the legacy `Payment.RefundedAmount > 0` rows, runs the `MigrateRefundsAndPaymentStatus` migration, and asserts that:

- One `Refund` row exists per legacy partial refund.
- The legacy column is dropped.
- Existing `Captured` rows with no refunds are unchanged.

---

## 30. Observability

### 30.1 Metrics (already enumerated in Part 2 §18.4)

A Grafana dashboard `Razorpay Operations` is shipped under `infra/grafana/dashboards/razorpay.json` with panels for:

- Webhook events received vs processed vs failed (per type).
- API call duration p50/p95/p99 per endpoint.
- Mandate funnel (Created → Authenticated → Active → Halted).
- Refund pipeline (Initiated → Pending → Processed/Failed).
- Disbursement source split (webhook vs polling) over time.
- Merchant balance trend.

### 30.2 Tracing

Every webhook gets an OpenTelemetry trace whose root span is `webhook.dispatch`. Child spans:

- `webhook.persist` (DB insert)
- `webhook.handle.{event_type}` (handler execution)
- inner spans for each Razorpay HTTP call made by the handler (e.g. `razorpay.api.GET /v1/payments/{id}`)

Borrower-initiated flows propagate `traceparent` from the Blazor client through to outbound Razorpay HTTP calls so the entire EMI-payment lifecycle can be viewed as a single trace.

### 30.3 Alerting

| Alert | Severity | Trigger |
|-------|----------|---------|
| Webhook backlog | Warning | `webhook.events_received - webhook.events_processed > 50` for 5 min |
| Webhook 5xx | Critical | Any 5xx response from `/payments/webhook` |
| Razorpay API errors | Warning | `> 5%` 5xx for 10 min |
| Merchant balance low | Critical | balance < 7-day-avg-disbursement |
| Mandate stuck | Warning | > 5 mandates in `Created` for > 24 h |
| Dispute deadline | Warning | dispute with `RespondBy < 24 h` and no evidence |

Alerts go to PagerDuty for `Critical`, Slack for `Warning`.

### 30.4 Health Checks

Existing `RazorpayHealthCheck` is extended to:

- Verify `Mode` matches key prefix (so a misconfigured pod fails its readiness probe).
- Ping `GET /v1/payments/all?count=1` (the cheapest authenticated GET) instead of the heavier endpoint currently used.
- Cache the result for `Razorpay:HealthCheckCacheSeconds` (default 30) to avoid hammering Razorpay on every probe.

Health endpoints: `/health/live`, `/health/ready`, `/health/razorpay` (detailed).

---

## 31. Sandbox → Live Cutover Playbook

This is the operational checklist that turns the *"only config changes"* claim into a runbook. It must be followed in order.

### 31.1 Pre-Flight (T-7 days)

| # | Check | How |
|---|-------|-----|
| 1 | Razorpay Live account is **fully KYC-verified** | Razorpay Dashboard → KYC complete |
| 2 | Live API keys generated and stored in Key Vault | Key Vault entries `Razorpay--KeyId`, `Razorpay--KeySecret` |
| 3 | Live webhook secret generated; webhook URL `https://api.velocitycredit.com/api/v1/payments/webhook` registered in Razorpay Dashboard | Razorpay Dashboard → Webhooks |
| 4 | All 22 webhook event types subscribed | Dashboard → Webhooks → Edit |
| 5 | IP allow-list populated with Razorpay's published IP ranges | Set `Razorpay__WebhookIpAllowList` in App Config |
| 6 | `DefaultSubscriptionPlanId` for Live created | Razorpay Dashboard → Plans |
| 7 | Settlement bank account verified | Razorpay Dashboard → Settlements |
| 8 | Funding plan in place (Velocity bank → Razorpay top-up cadence) | Operations playbook |
| 9 | Reconciliation lane queries return ≤ 1 s on prod-like data | Azure DB query insights |

### 31.2 Cutover (T-0)

| # | Step | Configuration change | Expected outcome |
|---|------|-----------------------|------------------|
| 1 | Drain traffic — put borrower app in maintenance | App Service `IsReadOnly=true` | Borrowers see maintenance page |
| 2 | Cancel all `Active` Sandbox mandates | `dotnet vc-tools mandates cancel-all --mode Sandbox` | All Sandbox mandates close |
| 3 | Flip `Razorpay__Mode` to `Live` | App Configuration update | `RazorpayOptionsValidator` runs at next pod start |
| 4 | Inject Live `KeyId`, `KeySecret`, `WebhookSecret` from Key Vault | App Configuration | (no app code changes) |
| 5 | Set `Razorpay__EnableDisbursementPollingFallback = false` | App Configuration | Webhook becomes single source of truth |
| 6 | Set `Razorpay__Reconciliation__AutoFetchSettlements = true` | App Configuration | Nightly settlement import enabled |
| 7 | Rolling restart of `Api`, `AdminApi`, AppHost | Deployment slot swap | Pods re-read options on boot |
| 8 | Verify boot-time validator passed | Watch app logs | No `RazorpayOptionsValidator` errors |
| 9 | Send a Live webhook **test event** from Razorpay Dashboard | Razorpay → Webhooks → Send test | `WebhookEvent` row appears with `Status = Skipped (test event)` |
| 10 | Verify `AdminRazorpaySettings.razor` shows `Mode = LIVE` and a green health-check ping | Browser | Operator confirms before opening traffic |
| 11 | Take borrower app out of maintenance | App Service flag flip | Real traffic resumes |
| 12 | Run a small end-to-end Live test: ₹1 EMI from a controlled internal account | Internal test borrower | Payment Captured; refund issued; balance reflects |

### 31.3 Post-Flight (T+1 day)

- Reconciliation report for Day 0 should reconcile cleanly (≤ 5 OnlyInDb items, all explained by next-day settlements).
- Dispute alerts wired to PagerDuty validated by sending a test alert.
- Razorpay Dashboard webhook delivery success rate ≥ 99.5%.
- Funding ledger shows the day's first disbursement and the corresponding balance debit.

### 31.4 Rollback

If anything in §31.2 fails:

1. Flip `Razorpay__Mode` back to `Sandbox` in App Configuration.
2. Restore Sandbox keys (kept in Key Vault under `*-sandbox` aliases).
3. Pods restart; validator passes.
4. Sandbox traffic restored within 3 minutes.

There is **no schema rollback** because the migrations are mode-agnostic and back-compatible.

---

## 32. Performance Targets

| Operation | p99 latency target | Notes |
|-----------|---------------------|-------|
| `POST /payments/create-order` | < 800 ms | Includes 1× Razorpay API call |
| `POST /payments/verify` | < 200 ms | DB-only (HMAC + writes) |
| `POST /payments/webhook` | < 150 ms (return) | Insert WebhookEvent + dispatch async if backlog grows |
| `POST /admin/payments/{id}/refund` | < 1.2 s | Includes 1× Razorpay API call |
| `GET /payments/auto-debit/{loanId}/charges` | < 250 ms | Paginated, indexed |
| `GET /admin/webhooks` (page 1) | < 350 ms | `(Status, ReceivedAt DESC)` index |
| Reconciliation run for a 24 h period | < 90 s | Async; runs in worker, not request |
| Disbursement webhook → Borrower UI update | < 8 s | 5 s polling + processing |

---

## 33. Implementation Order (8 Weeks)

| Week | Workstreams | Deliverables (gateable) |
|------|-------------|-------------------------|
| 1 | WS-1 | `RazorpayMode`, `RazorpayOptionsValidator`, `MockRazorpayService`, mode-aware DI, AdminRazorpaySettings page |
| 2 | WS-2 | `WebhookEvent` entity + migration, `IWebhookDispatcher`, IP allow-list middleware, refactored `ProcessWebhookCommandHandler`, AdminWebhookInbox screen |
| 3 | WS-3 (part 1) | `subscription.authenticated/activated/cancelled` handlers, `AutoDebitSetup.razor` consent dialog, `AutoDebitStatus.razor` skeleton |
| 4 | WS-3 (part 2) + WS-4 | `subscription.charged` + `IRecurringChargePaymentResolver`, transfer webhook handlers, `MandateStuckJob`, AutoDebitStatus polling, DisbursementStatus source pill |
| 5 | WS-5 | `Refund` entity + migration, refund webhook handlers, `PartiallyRefunded` status, `RefundReconcileJob`, AdminRefundDrawer, borrower refund timeline |
| 6 | WS-6 | `Dispute` entity + migration, dispute webhook handlers, `SubmitDisputeEvidence`, AdminDisputes + AdminDisputeDetail screens |
| 7 | WS-7 | Real `RazorpaySettlementsApiClient`, `SettlementImportJob`, reconciliation lanes, AdminReconciliation lane filter |
| 8 | WS-8 + Hardening | `MerchantFundingLedger`, balance pre-check, DPDP consent PDF, `AutoDebitCapMultiplier`, AdminFundingLedger screen, full E2E + load tests, cutover dry-run |

Each week ends with an integration-tested, demo-ready slice. WS-1 through WS-7 individually unblock real Sandbox use; WS-8 unblocks Live cutover.

---

## 34. Corner Cases & Decisions Log

| # | Corner case | Decision |
|---|-------------|----------|
| 1 | A `subscription.charged` arrives for a loan that has already been `Closed` | Resolver creates the Payment + Refund pair atomically: capture the charge, immediately initiate a full refund. Borrower notified. |
| 2 | Razorpay sends `transfer.processed` for a transfer the DB has no row for | `WebhookEvent.Status = Failed` with `LastError = "Unknown transfer"`. Admin investigates via Webhook Inbox. |
| 3 | Webhook signature valid but body cannot be parsed | Stored anyway with `Status = Failed`; admin can inspect raw body and replay after a code fix. |
| 4 | Same Razorpay payment ID arrives in both `payment.captured` and `payment.authorized` (out of order) | Existing handler is already idempotent; `payment.authorized` is logged and ignored. |
| 5 | Refund webhook arrives before our internal `Refund` row exists (we lost the synchronous response) | `RefundCreatedHandler` upserts the `Refund` row using the Razorpay-side data and links it to `Payment` via `notes.payment_id`. |
| 6 | Two admins click *"Retry"* on the same failed webhook | `WebhookEvent.RowVersion` optimistic concurrency → 409 to the second admin. |
| 7 | Razorpay rotates webhook IP allow-list | Operations runbook: re-fetch from `https://razorpay.com/docs/webhooks/troubleshoot/` monthly; update App Configuration. No code change. |
| 8 | Borrower's bank holds an auto-debit charge in `processed` for 24 h before settling | Reconciliation engine handles via the *next-day-settlement* check (§28.5). |
| 9 | Merchant balance goes negative (Razorpay grants overdraft) | Funding ledger records `BalanceAfter` as negative; admin alert; new disbursements blocked until top-up. |
| 10 | Loan product changes its `AutoDebitCapMultiplier` after a mandate is Active | Existing mandate keeps its original `MaxAmount`; new mandates pick up the new multiplier. |
| 11 | Razorpay deprecates an event type we listen for | Handler still registered but no events arrive; tests fail when the schema-validation script detects the removal — we then delete the handler and the corresponding row in `WebhookEventHandlerRegistry`. |
| 12 | DBA accidentally drops a `Refund` row | Forbidden by FK + audit; deletion only via soft-delete query that sets `IsDeleted` (entity does not honour soft-delete by config). Hard delete requires a DBA elevation. |
| 13 | `Razorpay:Mode = Live` with `KeyId = rzp_test_*` | `RazorpayOptionsValidator` fails startup. Pod will not become ready. |
| 14 | TLS certificate expired on Razorpay's webhook destination | Health-check ping fails (separate from webhook delivery); ops paged; Razorpay queues retries. |
| 15 | EMI payment captured webhook arrives **after** the loan is closed via foreclosure | Handler refuses the transition (state machine guard) and queues an admin alert; refund must be issued by ops. |
| 16 | A dispute is opened on a payment that has already been refunded | Dispute is recorded but reconciliation flags it; admin closes dispute citing the refund. |
| 17 | Borrower changes phone number/email after subscription created | We do **not** propagate to Razorpay (their customer profile is immutable for this subscription). Future mandates will use the new contact. |
| 18 | Deployment slot swap mid-webhook | The old pod completes its in-flight `WebhookEvent` insert before draining; the new pod resumes from there. The `WebhookEvent` table is the source of truth, so no event is lost. |

---

## 35. Definition of Done

The phase is complete when **all** of the following are true:

1. ✅ Every gap from `docs/RAZORPAY_FLOW_AND_GAPS.md` is closed (checked off explicitly in the PR description).
2. ✅ A developer can run `dotnet user-secrets set Razorpay:KeyId rzp_test_...` (plus `KeySecret`, `WebhookSecret`, `DefaultSubscriptionPlanId`) and complete a full end-to-end demo (disburse → pay EMI manually → set up auto-debit → simulate auto-debit charge → issue partial refund → reconcile) **without changing a single line of code**.
3. ✅ Switching to Live requires only changing `Razorpay__Mode = Live` and the four secret values; the boot-time validator confirms this contract.
4. ✅ Test coverage ≥ 90% on new application + domain code; integration tests pass against both `Mock` and `Sandbox` modes.
5. ✅ Playwright E2E covers the five scenarios in §29.3.
6. ✅ Grafana dashboard `Razorpay Operations` is live and all alerts are wired.
7. ✅ Cutover playbook §31 has been dry-run against a staging environment with Live keys provisioned in a sandbox subscription, and rollback verified.
8. ✅ Documentation updated: `docs/RAZORPAY_FLOW_AND_GAPS.md` gets a *"Status: closed in <PR-link>"* footer; `docs/SYSTEM_ARCHITECTURE_OVERVIEW.md` and `docs/PROJECT_ROADMAP.md` reference this phase plan.

---

## 36. Recommendations Beyond This Phase

Items intentionally **out of scope** but worth tracking for future phases:

- **Multi-PSP abstraction.** The `IRazorpayService` could be lifted to `IPaymentGatewayService` with Razorpay as one implementation. Useful only if Velocity ever onboards Cashfree / PayU as a fallback.
- **Hosted Checkout v2.** Razorpay's newer hosted checkout (`/v2/checkout/embed`) reduces the need for the JS interop bridge; revisit when Razorpay deprecates the current SDK.
- **Pre-authorization holds.** For corporate / business loans where we want to pre-authorize a card before disbursement.
- **Statement-of-account export to borrowers.** Once `Refund`, `Dispute`, and full payment history are richly modelled, generating a year-end statement PDF becomes trivial.
- **Realtime UI updates.** Today auto-debit charge UI updates rely on polling; SignalR push from the webhook handler would feel snappier (Phase 7+).

---

*End of phase plan.*

---

## Implementation status — 2026-05-02

> This footer captures the actual state of the codebase after the
> cross-cutting work was implemented. Prior phases (01-OVERVIEW,
> 02-APPLICATION_AND_INFRA, 03-FRONTEND_AND_ADMIN) had already shipped most
> of the building blocks; the changes below close the §27–§30 gaps that
> were still open.

### §27.1 Logging
- `src/VelocityCredit.Infrastructure/Logging/RazorpayLogRedactor.cs`
  redacts `KeySecret`, `WebhookSecret`, `Authorization`, `Cookie`,
  `X-Razorpay-Signature`, `card`, `vpa`, `bank_account` from JSON bodies and
  HTTP headers before logging. Falls back to substring redaction for
  malformed JSON. Used by the dispatcher and OTel handler.

### §27.2 Webhook body cap
- `RazorpayOptions.MaxWebhookBodyBytes` (default **64 KB**, validator floor
  1 KB).
- `PaymentsController.Webhook` rejects oversize requests with **HTTP 413**
  *before* HMAC verification, using both the `Content-Length` fast-path and
  a bounded reader so a lying header cannot bypass the cap.

### §27.3 Free-text caps
- `Dispute.Resolution` raised from 500 → **512** characters
  (`AdjustDisputeResolutionLength` migration). `Refund.Reason` was already at 512.

### §27.4 4-eyes refund control
- `RazorpayOptions.RefundDualApprovalThresholdRupees` (default
  **₹50,000**; `0` disables the requirement).
- `InitiateRefundCommand` gains `SecondaryApproverId`; the handler rejects
  refunds at/above the threshold when the approver is missing, equal to the
  initiator, or `Guid.Empty`. AdminApi `AdminRefundRequest` carries the new
  field.

### §27.5 Validation
- `RazorpayOptionsValidator` extended with rules for
  `MaxWebhookBodyBytes`, `RefundDualApprovalThresholdRupees`, and
  `HealthCheckCacheSeconds`.

### §27.6 Admin rate limiting
- AdminApi registers a **per-admin token-bucket limiter** (claims
  `NameIdentifier` partition; falls back to remote IP, then `"anon"`).
  Tunable via `RateLimiting:Admin:PermitsPerMinute` (default 120) and
  `RateLimiting:Admin:BurstCapacity` (default 30). Health/OpenAPI/Scalar
  paths are exempt; webhook intake lives on the borrower API and is
  unaffected.

### §28 Reconciliation Disputes lane
- `Infrastructure/Services/DisputesReconciliation.cs` provides a pure
  matching algorithm (`Match(chargebacks, disputes)`) returning per-row
  status (`Matched`, `AmountMismatch`, `MissingInDb`, `MissingInRazorpay`)
  plus aggregate stats. Match key = Razorpay dispute id, fallback = payment
  id. Tolerance = ₹1.00.
- **Wired into `ReconciliationEngine`** via `IRazorpayChargebackSource`
  (default impl `StubRazorpayChargebackSource` returns 0 rows until the
  real Razorpay Adjustments API integration replaces it). Dispute-lane
  rows reuse `ReconciliationItem` and are tagged in `RazorpaySettlementId`
  with prefix `chargeback:adj_xxx` or `dispute:disp_xxx` so admin UIs can
  filter the lane apart from the payments lane without a schema change.
  Lane failure is contained — the payments lane still completes.

### §30.2 Distributed tracing
- `Infrastructure/Telemetry/RazorpayActivitySource.cs` exposes a single
  `ActivitySource` (`VelocityCredit.Razorpay`).
- Spans emitted: `razorpay.webhook.dispatch`, `razorpay.webhook.persist`,
  `razorpay.webhook.handle.{event_type}`. The
  `razorpay.api.{METHOD} {endpoint}` value is now applied as a tag
  (`razorpay.api.span`) on the standard HttpClient client span — emitting
  it as a *second* `Client` span produced duplicate nested traces for
  every outbound call (`AddHttpClientInstrumentation` already covers the
  client span). Razorpay-specific tags (`razorpay.endpoint`,
  `razorpay.method`, `razorpay.status`, `razorpay.api.span`) are attached
  to that single span.
- Registered with OpenTelemetry via `AddSource("VelocityCredit.Razorpay")`
  in `VelocityCredit.ServiceDefaults`.

### §30.4 Health checks
- `RazorpayHealthCheck` now (a) verifies Mode/key prefix consistency
  before any I/O, (b) skips the API call entirely in `Mock` mode, (c)
  pings `/v1/payments?count=1` (cheapest authenticated GET), and (d)
  caches the result for `RazorpayOptions.HealthCheckCacheSeconds`
  (default 30s; `0` disables caching). The cache is keyed on a
  fingerprint of the live `(Mode, KeyId, BaseUrl)` so a credential
  rotation or `Live↔Test` switch invalidates the cached probe
  immediately rather than waiting up to TTL seconds.
- `/health/razorpay` endpoint mapped on **both** Api and AdminApi.
- The Razorpay health check is registered **once** in
  `AddRazorpayPlatform` with the unified tag set
  `[razorpay,ready,external,payment]` so `/health/razorpay`, the
  readiness probe, and the legacy tag-based filters all resolve from
  the same registration. The earlier duplicate registration in
  `AddPhase3HealthChecks` was removed.

### App settings
- `Razorpay` block (with all new options) added to
  `src/VelocityCredit.Api/appsettings.json` and
  `src/VelocityCredit.AdminApi/appsettings.json`. AdminApi additionally
  carries the `RateLimiting:Admin` block.

### Test coverage (new in this slice)
- `RazorpayLogRedactorTests` — JSON walk, header allow-list, malformed
  input fallback, case-insensitive property names.
- `RazorpayActivitySourceTests` — span name format + listener round-trip.
- `DisputesReconciliationTests` — full match matrix incl. tolerance,
  no-double-count, null-arg, empty-input edge cases.
- `InitiateRefundCommandHandlerDualApprovalTests` — 4-eyes happy and
  rejection paths plus the `threshold == 0` disable case.
- `PaymentsControllerWebhookSizeCapTests` — 413 paths (both honest and
  lying `Content-Length`), 400 paths, success path.
- `RazorpayHealthCheckTests` — extended for Mode/key-prefix mismatch,
  Mock mode, caching enabled/disabled.
- `RazorpayOptionsValidatorTests` — coverage for new validation rules.

**Result:** 2592 unit tests passing, 0 failing.

### Manual testing
End-to-end verification against a live Razorpay sandbox is documented in
[`MANUAL_TESTING_GUIDE.md`](MANUAL_TESTING_GUIDE.md): credentials setup,
secrets configuration, ngrok tunnel for webhooks, and per-section
walk-throughs for each Phase 04 item.
