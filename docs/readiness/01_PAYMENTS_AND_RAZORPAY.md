# 01 — Payments & Razorpay

> **Status:** 🟢 Implemented — the 9 stubbed payment command handlers have been replaced with real implementations that talk to Razorpay via `IRazorpayService`. Manual testing is unblocked once `Razorpay:KeyId`/`KeySecret`/`WebhookSecret` are configured.

---

## 1. Current State

`src/VelocityCredit.Application/Payments/Handlers/PaymentCommandStubs.cs` has been **deleted**. Each of the former stubs is now its own file under `src/VelocityCredit.Application/Payments/Handlers/` and orchestrates the Razorpay API through the `IRazorpayService` abstraction (`src/VelocityCredit.Application/Abstractions/IRazorpayService.cs`, implemented by `src/VelocityCredit.Infrastructure/Services/RazorpayService.cs`).

### Implemented command handlers (9)

| Handler | Command | Surfaced by (API route) | Surfaced by (UI page) | Behaviour summary |
|---------|---------|-------------------------|-----------------------|-------------------|
| `CreatePaymentOrderCommandHandler` | `CreatePaymentOrderCommand` | `POST /payments/create-order` | `PayEmi.razor` | Validates EMI/loan state, calls `IRazorpayService.CreateOrderAsync`, persists a `Payment` row in `Processing`, returns the Razorpay order ID. Idempotent via receipt `vc-emi-{loanId}-{emiId}`. |
| `VerifyPaymentCommandHandler` | `VerifyPaymentCommand` | `POST /payments/verify` | `PayEmi.razor` (callback) | Verifies HMAC signature, captures payment, records `Emi.RecordPayment`, updates loan outstanding, appends `PaymentStatusHistory`. |
| `ProcessWebhookCommandHandler` | `ProcessWebhookCommand` | `POST /payments/webhook` | — (server-only) | Verifies `X-Razorpay-Signature`, parses the event JSON, handles `payment.captured` / `payment.authorized` / `payment.failed`, dedupes on `RazorpayPaymentId`. |
| `SetupAutoDebitCommandHandler` | `SetupAutoDebitCommand` | `POST /payments/auto-debit/{loanId}/setup` | `AutoDebitSetup.razor` | Creates a Razorpay customer + subscription against `Razorpay:DefaultSubscriptionPlanId`, persists an `AutoDebitMandate` in `Created`. |
| `CancelAutoDebitCommandHandler` | `CancelAutoDebitCommand` | `DELETE /payments/auto-debit/{id}` | `AutoDebitSetup.razor` | Calls `CancelSubscriptionAsync` and transitions the mandate to `Cancelled`. |
| `CreateForeclosureOrderCommandHandler` | `CreateForeclosureOrderCommand` | `POST /payments/foreclosure/create-order` | `LoanDetail.razor` | Computes outstanding principal + accrued interest + prepayment penalty (from the originating `LoanProduct`), creates a Razorpay order, stores the figures on the loan. |
| `CompleteForeclosurePaymentCommandHandler` | `CompleteForeclosurePaymentCommand` | `POST /payments/foreclosure/complete` | `LoanDetail.razor` | Verifies the foreclosure payment signature, waives remaining EMIs, closes the loan via `Loan.CompleteForeclosure`. |
| `InitiateDisbursementCommandHandler` | `InitiateDisbursementCommand` | `POST /admin/loans/{id}/disburse` | `InitiateDisbursementDialog.razor` | Submits a Razorpay Routes transfer, persists a `DisbursementTransfer`, transitions the loan to `Active`. The existing `DisbursementPollingJob` continues to record UTR + completion. |
| `InitiateRefundCommandHandler` | `InitiateRefundCommand` | `POST /admin/payments/{id}/refund` | `AdminPayments` UI | Calls `CreateRefundAsync`, updates `Payment` via `Refund(...)`, appends status history. |

All command handlers use the existing pipeline behaviors — `TransactionBehavior` (for `ITransactionalCommand`), `IdempotencyBehavior` (for `IIdempotentCommand`), `ValidationBehavior`, and `PerformanceBehavior`.

---

## 2. What Was Implemented

### 2.1 Razorpay client wiring ✅

- `IRazorpayService` in `src/VelocityCredit.Application/Abstractions/IRazorpayService.cs` covers orders, signature verification, payment detail fetch, routes transfers, subscriptions, customer creation, subscription cancellation, and refunds.
- `RazorpayService` in `src/VelocityCredit.Infrastructure/Services/RazorpayService.cs` is a thin HTTP wrapper over `https://api.razorpay.com/v1/` that uses Basic auth (key_id:key_secret) and computes HMAC-SHA256 signatures for payment + webhook verification.
- Registered in `src/VelocityCredit.Infrastructure/DependencyInjection.cs`; configuration is bound from `Razorpay:*` via `RazorpayOptions` (see §3).
- Added `DefaultSubscriptionPlanId` to both `IRazorpayService` and `RazorpayOptions` so `SetupAutoDebitCommandHandler` can obtain the plan id without crossing layer boundaries.

### 2.2 Handler replacements ✅

The list in §1 describes each one. Key design choices:

- **State transitions are always performed through the domain methods** on `Payment`, `Emi`, `Loan`, `DisbursementTransfer`, and `AutoDebitMandate` (for example `Payment.MarkAsCaptured`, `Loan.CompleteForeclosure`, `DisbursementTransfer.MarkAsProcessing`). The handlers never reach into `EntityState` directly.
- **Idempotency:** receipt keys follow `vc-emi-{loanId}-{emiId}` and `vc-foreclosure-{loanId}`. The pre-existing `IdempotencyBehavior` short-circuits when a receipt already maps to a `Captured` payment; the `CreatePaymentOrder` / `CreateForeclosureOrder` handlers additionally return the existing open order when a non-failed payment already exists for that receipt, so the gateway never sees a duplicate order.
- **Atomicity:** `InitiateDisbursementCommand`, `InitiateRefundCommand`, and `CompleteForeclosurePaymentCommand` are `ITransactionalCommand`, so the MediatR `TransactionBehavior` wraps each handler in a DB transaction.
- **Webhook dedupe:** `ProcessWebhookCommandHandler` first looks up by `RazorpayPaymentId` (which has a unique filtered index) before mutating any state.
- **Failure paths:** any exception from `IRazorpayService` is caught and turned into a `Result<T>.Failure(...)` so the controller returns a sanitised 400, rather than a 500.

### 2.3 Prototype-grade fake (not required — not added)

Real Razorpay keys are enough to exercise the flow against the Razorpay sandbox, so we have *not* added a `FakeRazorpayService`. If a future contributor wants to ship one, they should implement it behind `Razorpay:UseFakeClient` and register it conditionally in `DependencyInjection.cs`; the rest of the pipeline is agnostic to the implementation.

### 2.4 Idempotency + audit ✅

- Unique filtered index `IX_Payments_RazorpayPaymentId` already exists — see `src/VelocityCredit.Infrastructure/Persistence/Configurations/Payments/PaymentConfiguration.cs` and migration `20260416075819_AddNewEntities.cs`.
- `Payment.OrchestrationAudit` column is already present on the domain entity and mapped by EF. Handlers can call `Payment.SetOrchestrationAudit(json)` to persist the `PaymentOrchestrationContext` trail.
- Every status transition is logged through `IPaymentStatusHistoryRepository` with `ChangedBy = "<userId>"` or `"Razorpay-Webhook"`, providing a tamper-evident audit trail.

---

## 3. Configuration required for manual testing

### `appsettings.Development.json`

```json
{
  "Razorpay": {
    "KeyId": "<RAZORPAY_TEST_KEY_ID>",
    "KeySecret": "<RAZORPAY_TEST_KEY_SECRET>",
    "WebhookSecret": "<RAZORPAY_TEST_WEBHOOK_SECRET>",
    "BaseUrl": "https://api.razorpay.com/v1/",
    "DefaultSubscriptionPlanId": "<RAZORPAY_PLAN_ID>"
  }
}
```

Use **User Secrets** (`dotnet user-secrets set "Razorpay:KeySecret" "..."`) for the secrets in development. `DefaultSubscriptionPlanId` is only required for the auto-debit flow — leave it empty and `SetupAutoDebit` will return a descriptive failure instead of crashing.

### Razorpay test cards

- Card: `4111 1111 1111 1111`, CVV: any 3 digits, Expiry: any future date
- UPI: `success@razorpay` (success), `failure@razorpay` (failure)

### Webhook testing

Use the Razorpay Dashboard → Webhooks → "Test" to send `payment.captured` / `payment.failed` events to `POST /api/v1/payments/webhook`. The body is verified using HMAC-SHA256 against `Razorpay:WebhookSecret`; see `RazorpaySignatureVerificationTests` for the reference vectors.

---

## 4. Tester flow — end-to-end

1. Run `dotnet ef database update --project src/VelocityCredit.Infrastructure` to apply migrations.
2. Seed a loan using the admin UI (or SQL) and approve the application so it reaches `PendingDisbursement`.
3. Admin → Disburse the loan (`POST /admin/loans/{id}/disburse`). The loan flips to `Active` and a `DisbursementTransfer` row appears with `RazorpayTransferId` populated. The background `DisbursementPollingJob` picks up UTR confirmation.
4. As the borrower, pay an EMI via `POST /payments/create-order` → open Razorpay Checkout → `POST /payments/verify`. The EMI becomes `Paid` and the loan's outstanding drops.
5. (Optional) Set up auto-debit: `POST /payments/auto-debit/{loanId}/setup`, complete the e-mandate flow via the returned `short_url`.
6. (Optional) Foreclose: `POST /payments/foreclosure/create-order` → checkout → `POST /payments/foreclosure/complete`. The loan is `Closed`; remaining EMIs are waived.
7. Admin-initiated refund: `POST /admin/payments/{id}/refund`. The payment becomes `Refunded`.
8. Verify dashboards and payment history reflect each state change (`GET /payments/history`, `GET /payments/{id}`, `GET /payments/{id}/receipt`).

---

## 5. Exit criteria (sign-off for this document)

- [x] `IRazorpayService` abstraction added and DI-registered.
- [x] All 9 handlers in `PaymentCommandStubs.cs` replaced (or the file deleted entirely) by real handlers or a feature-flagged `FakeRazorpayService`. *(File deleted; real handlers live in individual files under `Application/Payments/Handlers/`.)*
- [x] HMAC-SHA256 webhook signature verification unit-tested with known Razorpay test vectors. *(See `tests/VelocityCredit.UnitTests/Infrastructure/Services/RazorpaySignatureVerificationTests.cs`.)*
- [x] `Payment.RazorpayPaymentId` has a unique index at the DB level. *(Filtered unique index `IX_Payments_RazorpayPaymentId` — `PaymentConfiguration.cs` + migration `20260416075819_AddNewEntities.cs`.)*
- [x] `docs/testing/03_AI_FEATURES_AND_CHATBOT_TESTING.md` and `docs/testing/04_ORCHESTRATION_AND_E2E_TESTING.md` reflect the final (real) tester flow.

---

**Previous:** [00 — Overview](00_OVERVIEW_AND_CHECKLIST.md) · **Next:** [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md)
