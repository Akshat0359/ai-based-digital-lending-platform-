# 01 — Payments & Razorpay

> **Status:** 🔴 P0 — Blocks the "Pay EMI", "Disburse Loan", "Auto-Debit", "Foreclosure" and "Refund" flows from being manually testable.

---

## 1. Current State

All Razorpay-dependent command handlers live in a single file:

> `src/VelocityCredit.Application/Payments/Handlers/PaymentCommandStubs.cs`

Each one returns `Result.Failure("… requires Razorpay SDK integration (Phase 4)")`. The controller surfaces exist and accept valid inputs, but the request short-circuits in the handler.

### Stubbed command handlers (9)

| Handler | Command | Surfaced by (API route) | Surfaced by (UI page) |
|---------|---------|-------------------------|-----------------------|
| `CreatePaymentOrderCommandHandler` | `CreatePaymentOrderCommand` | `POST /payments/create-order` | `PayEmi.razor` |
| `VerifyPaymentCommandHandler` | `VerifyPaymentCommand` | `POST /payments/verify` | `PayEmi.razor` (callback) |
| `ProcessWebhookCommandHandler` | `ProcessWebhookCommand` | `POST /payments/webhook` | — (server-only) |
| `SetupAutoDebitCommandHandler` | `SetupAutoDebitCommand` | `POST /payments/auto-debit/{loanId}/setup` | `AutoDebitSetup.razor` |
| `CancelAutoDebitCommandHandler` | `CancelAutoDebitCommand` | `DELETE /payments/auto-debit/{id}` | `AutoDebitSetup.razor` |
| `CreateForeclosureOrderCommandHandler` | `CreateForeclosureOrderCommand` | `POST /payments/foreclosure/create-order` | `LoanDetail.razor` |
| `CompleteForeclosurePaymentCommandHandler` | `CompleteForeclosurePaymentCommand` | `POST /payments/foreclosure/complete` | `LoanDetail.razor` |
| `InitiateDisbursementCommandHandler` | `InitiateDisbursementCommand` | `POST /admin/loans/{id}/disburse` | `InitiateDisbursementDialog.razor` |
| `InitiateRefundCommandHandler` | `InitiateRefundCommand` | `POST /admin/payments/{id}/refund` | `AdminPayments` UI |

---

## 2. What Remains to Implement

### 2.1 Razorpay client wiring (P0)

- Add a `IRazorpayService` abstraction in `VelocityCredit.Application/Abstractions/Payments/` with methods:
  - `CreateOrderAsync(amount, currency, receipt, notes)` → `RazorpayOrder`
  - `VerifyPaymentSignatureAsync(orderId, paymentId, signature)` → `bool`
  - `FetchPaymentAsync(paymentId)` → `RazorpayPayment`
  - `CreateRefundAsync(paymentId, amount, notes)` → `RazorpayRefund`
  - `CreateSubscriptionAsync(planId, totalCount, notes)` → `RazorpaySubscription`
  - `CancelSubscriptionAsync(subscriptionId)` → `bool`
  - `CreateTransferAsync(accountId, amount, currency, notes)` → `RazorpayTransfer` *(for Routes disbursements)*
- Implement `RazorpayService` in `VelocityCredit.Infrastructure/Services/` using the official Razorpay .NET SDK.
- Register it in `Infrastructure/DependencyInjection.cs` only when `Razorpay:KeyId` is present.
- Add a `FakeRazorpayService` for prototype use — see §2.3.

### 2.2 Replace each of the 9 stubs with real handlers

- `CreatePaymentOrderCommandHandler` → validate EMI/loan state → call `IRazorpayService.CreateOrderAsync` → persist a `PaymentAttempt` with `Status = Created`.
- `VerifyPaymentCommandHandler` → verify signature → update attempt → mark EMI as `Paid`.
- `ProcessWebhookCommandHandler` → verify `X-Razorpay-Signature` via HMAC-SHA256 → dedupe on `RazorpayPaymentId` → mark EMI paid → close loan if last EMI.
- `SetupAutoDebitCommandHandler` / `CancelAutoDebitCommandHandler` → wrap Razorpay Subscriptions API.
- `CreateForeclosureOrderCommandHandler` → compute foreclosure amount (remaining principal + penalty) → create order.
- `CompleteForeclosurePaymentCommandHandler` → verify payment → mark remaining EMIs paid (or closed) → set `Loan.Status = Closed`, `ClosureType = Foreclosure`.
- `InitiateDisbursementCommandHandler` → Razorpay Routes transfer → persist `Disbursement` row.
- `InitiateRefundCommandHandler` → `CreateRefundAsync` → persist refund + update payment.

> Each handler must be wrapped in the planned `TransactionBehavior` or use explicit `IUnitOfWork` transactions to keep EMI/Loan/Payment updates atomic.

### 2.3 Prototype-grade fake (optional, but recommended)

If obtaining Razorpay test keys is out of scope for the prototype:

- Add `FakeRazorpayService` in `Infrastructure/Services/` that returns deterministic fake order/payment/refund IDs (`fake_ord_*`, `fake_pay_*`) and always reports signatures as valid.
- Wire it behind a feature flag: `Razorpay:UseFakeClient = true` in `appsettings.Development.json`.
- Document clearly in the testing doc that this is **not** a production integration.

### 2.4 Idempotency + audit

- Add unique DB index `IX_Payment_RazorpayPaymentId` (already called out in the roadmap) before turning on webhook processing.
- Add `Payment.OrchestrationAudit` column (JSON) for the `PaymentOrchestrationContext` audit trail described in the roadmap.
- Add `IdempotencyKey` handling for `POST /payments/create-order` to protect against double-clicks.

---

## 3. Configuration required for manual testing

### `appsettings.Development.json`

```json
{
  "Razorpay": {
    "KeyId": "<RAZORPAY_TEST_KEY_ID>",
    "KeySecret": "<RAZORPAY_TEST_KEY_SECRET>",
    "WebhookSecret": "<RAZORPAY_TEST_WEBHOOK_SECRET>",
    "UseFakeClient": false
  }
}
```

Use **User Secrets** (`dotnet user-secrets set "Razorpay:KeySecret" "..."`) for the secrets in development.

### Razorpay test cards

- Card: `4111 1111 1111 1111`, CVV: any 3 digits, Expiry: any future date
- UPI: `success@razorpay` (success), `failure@razorpay` (failure)

---

## 4. Workaround for manual testing **today**

Until real handlers land, a tester can:

1. Manually create a `Payment` row against an EMI via SQL, then mark the EMI as `Paid`.
2. Call `POST /admin/payments/{id}/reconcile` once that admin endpoint is implemented (see [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md)).
3. Verify dashboards and repayment schedule reflect the payment.

Document this workaround verbatim in [`docs/testing/04_ORCHESTRATION_AND_E2E_TESTING.md` → Section 6](../testing/04_ORCHESTRATION_AND_E2E_TESTING.md).

---

## 5. Exit criteria (sign-off for this document)

- [ ] `IRazorpayService` abstraction added and DI-registered.
- [ ] All 9 handlers in `PaymentCommandStubs.cs` replaced (or the file deleted entirely) by real handlers or a feature-flagged `FakeRazorpayService`.
- [ ] HMAC-SHA256 webhook signature verification unit-tested with known Razorpay test vectors.
- [ ] `Payment.RazorpayPaymentId` has a unique index at the DB level.
- [ ] `docs/testing/03_AI_FEATURES_AND_CHATBOT_TESTING.md` and `docs/testing/04_ORCHESTRATION_AND_E2E_TESTING.md` updated with the final (real or fake) tester flow.

---

**Previous:** [00 — Overview](00_OVERVIEW_AND_CHECKLIST.md) · **Next:** [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md)
