# Document 5: Gap Analysis & Missing Features Report

> 📋 **See also:** [`docs/readiness/`](../readiness/README.md) — the **forward-looking** counterpart to this document. Where this file catalogues gaps against the current build for test-planning purposes, `docs/readiness/` splits each remaining item into a focused "what to implement next, with exit criteria" document, culminating in a consolidated go/no-go checklist at [`08_MANUAL_TEST_READINESS_CHECKLIST.md`](../readiness/08_MANUAL_TEST_READINESS_CHECKLIST.md).

## Table of Contents

1. [Summary of What's Implemented](#1-summary-of-whats-implemented)
2. [Missing or Incomplete Features](#2-missing-or-incomplete-features)
3. [Configuration Requirements](#3-configuration-requirements)
4. [Testing Limitations & Workarounds](#4-testing-limitations--workarounds)
5. [Known Stub Implementations](#5-known-stub-implementations)
6. [Recommended Pre-Testing Checklist](#6-recommended-pre-testing-checklist)

---

## 1. Summary of What's Implemented

### ✅ Fully Implemented and Testable

| Module | Feature | API | UI Page |
|--------|---------|-----|---------|
| **Auth** | User Registration | ✅ POST /authentication/register | ✅ /register |
| **Auth** | User Login | ✅ POST /authentication/login | ✅ /login |
| **Auth** | Refresh Token | ✅ POST /authentication/refresh-token | ✅ (automatic) |
| **Auth** | Logout | ✅ POST /authentication/logout | ✅ (UI button) |
| **Auth** | Change Password | ✅ POST /authentication/change-password | — |
| **Auth** | Forgot Password | ✅ POST /authentication/forgot-password | ✅ /forgot-password |
| **Auth** | Reset Password | ✅ POST /authentication/reset-password | ✅ /reset-password |
| **Auth** | Email Confirmation | ✅ POST /authentication/confirm-email | ✅ /verify-email |
| **Borrower** | Create Profile | ✅ POST /borrower/profile | ✅ /onboarding |
| **Borrower** | Get Profile | ✅ GET /borrower/profile | ✅ |
| **Borrower** | Update Profile | ✅ PUT /borrower/profile | ✅ |
| **Borrower** | Submit KYC | ✅ POST /borrower/kyc/submit | ✅ |
| **Analytics** | Upload Bank Statement | ✅ POST /analytics/upload | ✅ /analytics/upload |
| **Analytics** | List Transaction Logs | ✅ GET /analytics/logs | ✅ |
| **Analytics** | View Transactions | ✅ GET /analytics/logs/{id}/transactions | ✅ Transaction Viewer |
| **Analytics** | Financial Statement | ✅ GET /analytics/logs/{id}/statement | ✅ Financial Statement page |
| **Analytics** | Income Analysis | ✅ GET /analytics/logs/{id}/income | ✅ Income Analysis page |
| **Analytics** | Expense Analysis | ✅ GET /analytics/logs/{id}/expenses | ✅ Expense Analysis page |
| **Analytics** | Savings Analysis | ✅ GET /analytics/logs/{id}/savings | ✅ Savings Analysis page |
| **Analytics** | Category Override | ✅ PUT /analytics/transactions/{id}/category | ✅ |
| **AI** | Credit Scoring | ✅ POST /ai/credit-score | ✅ Credit Assessment page |
| **AI** | Credit Assessment | ✅ GET /ai/credit-score/{borrowerId} | ✅ |
| **AI** | Financial Health | ✅ GET /ai/financial-health/{borrowerId} | ✅ Financial Insights page |
| **AI** | Loan Recommendations | ✅ GET /ai/recommendations/{borrowerId} | ✅ Loan Recommendations page |
| **AI** | Anomaly Alerts | ✅ GET /ai/anomalies/{borrowerId} | ✅ |
| **AI** | Dismiss Anomaly | ✅ POST /ai/anomalies/{id}/dismiss | ✅ |
| **AI** | Chatbot Send Message | ✅ POST /chatbot/message | ✅ Chatbot page |
| **AI** | List Conversations | ✅ GET /chatbot/conversations | ✅ |
| **AI** | Get Messages | ✅ GET /chatbot/conversations/{id}/messages | ✅ |
| **Lending** | Loan Products List | ✅ GET /loan-products | ✅ Loan Products page |
| **Lending** | Product Detail | ✅ GET /loan-products/{id} | ✅ |
| **Lending** | EMI Calculator | ✅ GET /loan-products/calculator | ✅ EMI Calculator page |
| **Lending** | Eligibility Check | ✅ GET /loan-products/{id}/eligibility | ✅ |
| **Lending** | Create Application | ✅ POST /applications | ✅ Loan Apply page |
| **Lending** | Save Wizard Step | ✅ PUT /applications/{id}/step | ✅ |
| **Lending** | Submit Application | ✅ POST /applications/{id}/submit | ✅ |
| **Lending** | Cancel Application | ✅ POST /applications/{id}/cancel | ✅ |
| **Lending** | Add Guarantor | ✅ POST /applications/{id}/guarantors | ✅ |
| **Lending** | Remove Guarantor | ✅ DELETE /applications/{id}/guarantors/{gId} | ✅ |
| **Lending** | My Applications | ✅ GET /applications/my | ✅ |
| **Lending** | My Loans | ✅ GET /loans/my | ✅ My Loans page |
| **Lending** | Loan Detail | ✅ GET /loans/{id} | ✅ Loan Detail page |
| **Lending** | Repayment Schedule | ✅ GET /loans/{id}/schedule | ✅ Repayment Schedule page |
| **Lending** | Dashboard Summary | ✅ GET /loans/dashboard | ✅ Dashboard page |
| **Payments** | Create Order | ⚠️ POST /payments/create-order (stub) | ✅ Pay EMI page |
| **Payments** | Verify Payment | ⚠️ POST /payments/verify (stub) | ✅ |
| **Payments** | Webhook | ⚠️ POST /payments/webhook (stub) | — (server-side) |
| **Payments** | Payment History | ✅ GET /payments/history | ✅ Payment History page |
| **Payments** | Payment Detail | ✅ GET /payments/{id} | ✅ |
| **Payments** | Payment Receipt | ✅ GET /payments/{id}/receipt | ✅ Payment Receipt page |
| **Payments** | Foreclosure Order | ⚠️ POST /payments/foreclosure/create-order (stub) | ✅ |
| **Payments** | Complete Foreclosure | ⚠️ POST /payments/foreclosure/complete (stub) | ✅ |
| **Payments** | Disbursement Status | ✅ GET /payments/disbursements/by-loan/{id} | ✅ Disbursement Status page |
| **Payments** | Auto-Debit Status | ✅ GET /payments/auto-debit/{loanId} | ✅ Auto-Debit Setup page |
| **Payments** | Setup Auto-Debit | ⚠️ POST /payments/auto-debit/{id}/setup (stub) | ✅ |
| **Payments** | Cancel Auto-Debit | ⚠️ DELETE /payments/auto-debit/{id} (stub) | ✅ |
| **Documents** | Upload Document | ✅ POST /documents/upload | ✅ |

### Admin API Features

| Feature | API | UI Page |
|---------|-----|---------|
| Application Queue | ✅ GET /admin/applications | ✅ Admin Applications Queue |
| Application Detail | ✅ GET /admin/applications/{id} | ✅ Admin Application Review |
| Pick Up Application | ✅ POST /admin/applications/{id}/pick-up | ✅ |
| Review Application | ✅ POST /admin/applications/{id}/review | ✅ |
| AI Dashboard | ✅ GET /admin/ai/dashboard | ✅ Admin AI Dashboard |
| All Credit Assessments | ✅ GET /admin/ai/credit-scores | ✅ |
| Override Assessment | ✅ PUT /admin/ai/credit-scores/{id}/override | ✅ |
| Trigger Anomaly Detection | ✅ POST /admin/ai/anomalies/run | ✅ |
| Borrower Financial Statements | ✅ GET /admin/borrowers/{id}/financial-statements | ✅ Admin Log Analyzer |
| Admin Dashboard | ✅ Admin Dashboard endpoint | ✅ Admin Dashboard page |
| Admin Reconciliation | ✅ Reconciliation endpoints | ✅ Admin Reconciliation page |
| User Management | ✅ Users/Roles/Permissions endpoints | ✅ Admin User Management page |

---

## 2. Missing or Incomplete Features

### 🔴 Critical Gaps (Prevent Full Testing)

| # | Gap | Impact | Details |
|---|-----|--------|---------|
| 1 | **No XLSX/XLS/PDF Parser** | Only CSV bank statements can be tested | The `FileFormat` enum supports CSV, XLSX, XLS, PDF but only `CsvTransactionParser` is implemented. No `ExcelTransactionParser` or `PdfTransactionParser` exists. Users can only upload CSV files. |
| 2 | **Payment Handlers Require Razorpay Credentials** | Payment flow cannot be tested end-to-end without Razorpay sandbox keys | All payment command handlers now talk to the real Razorpay API through `IRazorpayService` (the previous `PaymentCommandStubs.cs` has been deleted). To exercise them end-to-end, configure `Razorpay:KeyId`, `Razorpay:KeySecret`, and `Razorpay:WebhookSecret` — see [01 — Payments & Razorpay § 3](../readiness/01_PAYMENTS_AND_RAZORPAY.md#3-configuration-required-for-manual-testing). Auto-debit additionally requires `Razorpay:DefaultSubscriptionPlanId`. |
| 3 | **Email/Notification Service Is Logging Only** | Email flows can't be tested in real email delivery | `LoggingNotificationSender` is used in all environments. Real email sending (e.g., SendGrid) is marked as `TODO`. Password reset tokens and email confirmations are logged to console instead of sent via email. |
| 4 | **Razorpay Not Configured** | Payment gateway testing blocked | `RazorpayOptions` requires `KeyId`, `KeySecret`, and `WebhookSecret`. Without test mode Razorpay credentials, payment create/verify/webhook flows will fail. |

### 🟡 Important Gaps

| # | Gap | Impact | Details |
|---|-----|--------|---------|
| 5 | **Initialization Is Not Automatic** | Testers must ensure migrations are applied and may still need manual admin setup | Default loan products are seeded by the EF migration `SeedLoanProducts` once database migrations have been applied. However, setup is not fully automatic: although there's an `InitializationController` in the Admin API, the main gap is the lack of automatic migration application and/or a convenient initialization flow for prerequisites such as admin users before testing the lending flow. |
| 6 | **KYC Admin Approval Not Obvious** | KYC stays in `Submitted` without admin action | After borrower submits KYC, it needs admin approval to move to `Verified`. Without admin KYC approval, the borrower may be blocked from creating loan applications. |
| 7 | **Chatbot Requires External LLM** | Full chatbot testing needs OpenAI key or Ollama | Without an API key, chatbot falls back to FAQ keyword matching. Rich conversational features (context retention, nuanced answers) can't be tested in fallback mode. |
| 8 | **ONNX Models Must Be Present** | AI scoring fails without model files | ONNX models (`credit_scoring_v1.onnx`, `financial_health_v3_rf_processed_input.onnx`, `anomaly_detection_v1.onnx`, `loan_recommendation_v1.onnx`) must exist in the configured `AI/Models` path. If missing, AI endpoints will return errors. |

### 🟢 Minor Gaps

| # | Gap | Impact | Details |
|---|-----|--------|---------|
| 9 | **No Download Endpoint for Documents** | Can upload but not download documents | `DocumentsController` only has upload. There's no GET endpoint to download/view uploaded documents. |
| 10 | **No Notification UI** | In-app notifications not testable through UI | While notification entities and background processing exist, there's no `/notifications` UI page for viewing in-app notifications. The `NotificationsController` exists but may be limited. |
| 11 | **No Application Tracker View** | No visual timeline for application status | The Frontend Screens Map plans a visual timeline at `/my-loans/{loanId}/track` but this may not be fully implemented. |
| 12 | **Admin KYC Verification Flow** | Admin KYC approval/rejection endpoints exist but need verification | Admin needs to approve/reject KYC before borrowers can proceed. Verify if `AdminBorrowersController` has the needed endpoints. |

---

## 3. Configuration Requirements

### Must-Configure Before Testing

| Config | Location | Required For |
|--------|----------|-------------|
| **Database** | Aspire / appsettings | All features |
| **OpenAI API Key** | `AI:OpenAI:ApiKey` (User Secrets / env var) — shared by chatbot + transaction categorization | Full chatbot testing + GPT-based transaction categorization |
| **Razorpay Keys** | `Razorpay:KeyId`, `Razorpay:KeySecret`, `Razorpay:WebhookSecret` | Payment testing |
| **ONNX Models** | `AI:ModelsPath` directory | AI credit scoring, health, recommendations, anomaly detection |

### Configuration Checklist

```json
// appsettings.Development.json additions needed:
{
  "AI": {
    "ModelsPath": "AI/Models",
    "OpenAI": {
      "ApiKey": "<YOUR_OPENAI_API_KEY>"
    },
    "Chatbot": {
      "Provider": "OpenAI",
      "ModelId": "gpt-5.4-nano"
    },
    "TransactionCategorization": {
      "ModelId": "gpt-5.4-nano"
    }
  },
  "Razorpay": {
    "KeyId": "<YOUR_RAZORPAY_KEY_ID>",
    "KeySecret": "<YOUR_RAZORPAY_KEY_SECRET>",
    "WebhookSecret": "<YOUR_RAZORPAY_WEBHOOK_SECRET>"
  }
}
```

> 🔑 **Shared key:** Both the chatbot and the transaction categorization service read the same `AI:OpenAI:ApiKey`. Provide it via **User Secrets** in development, never in `appsettings.json`. See [`docs/readiness/06_AI_AND_CONFIGURATION.md`](../readiness/06_AI_AND_CONFIGURATION.md).

---

## 4. Testing Limitations & Workarounds

### Limitation 1: Payment Handlers Are Stubs

**Impact:** Cannot complete full payment flow.

**Workaround:**
- Test payment API endpoints for request validation (they accept requests but return errors)
- Test payment history and receipt endpoints with seeded data
- For E2E testing, use admin API to manually change application/loan statuses

### Limitation 2: Email Delivery Not Configured

**Impact:** Cannot receive password reset emails or email confirmation links.

**Workaround:**
- Check Aspire Dashboard → API logs for logged tokens
- Password reset token is logged to console on `forgot-password` call
- Email confirmation token is logged during registration
- Extract tokens from logs and use them in reset-password/confirm-email API calls

### Limitation 3: CSV Only for Bank Statements

**Impact:** Cannot test XLSX, XLS, or PDF uploads.

**Workaround:**
- Create test CSV files (see Document 2 for sample formats)
- Convert any XLSX/XLS files to CSV before uploading
- PDF parsing would require OCR integration which is not implemented

### Limitation 4: Razorpay Not Configured

**Impact:** Payment creation and verification fail.

**Workaround:**
- To test Razorpay in test mode, create a free Razorpay account at https://dashboard.razorpay.com
- Use Test Mode keys (no real money involved)
- Razorpay test cards: `4111 1111 1111 1111` with any future expiry

### Limitation 5: ONNX Models May Be Missing

**Impact:** AI credit scoring, financial health, loan recommendations, and anomaly detection will fail.

**Workaround:**
- Check if models exist in the repo: `ls src/VelocityCredit.Infrastructure/AI/Models/`
- After building/running the app, verify they are copied to the app output under `AI/Models`
- If missing, the AI endpoints will return error responses
- Check startup logs for ONNX model loading messages
- AI warmup service (`AiModelWarmupService`) runs on startup to pre-load models

---

## 5. Former Stubs — Now Real Razorpay Handlers

The payment command handlers listed below previously returned `Result.Failure("... requires Razorpay SDK integration (Phase 4)")` from a single `PaymentCommandStubs.cs`. They have been replaced with real implementations and now talk to the Razorpay API through `IRazorpayService`. The stub file has been deleted.

| Handler | Command | Current behaviour |
|---------|---------|-------------------|
| `CreatePaymentOrderCommandHandler` | CreatePaymentOrderCommand | Creates a Razorpay order, persists `Payment` in `Processing`. |
| `VerifyPaymentCommandHandler` | VerifyPaymentCommand | Verifies HMAC signature, captures the payment, applies it to the EMI + loan outstanding. |
| `ProcessWebhookCommandHandler` | ProcessWebhookCommand | Verifies the webhook signature, handles `payment.captured` / `payment.authorized` / `payment.failed`, dedupes on `RazorpayPaymentId`. |
| `SetupAutoDebitCommandHandler` | SetupAutoDebitCommand | Creates a Razorpay customer + subscription against `Razorpay:DefaultSubscriptionPlanId`. |
| `CancelAutoDebitCommandHandler` | CancelAutoDebitCommand | Cancels the Razorpay subscription and transitions the mandate to `Cancelled`. |
| `CreateForeclosureOrderCommandHandler` | CreateForeclosureOrderCommand | Computes foreclosure amount (outstanding + accrued interest + penalty) and opens a Razorpay order. |
| `CompleteForeclosurePaymentCommandHandler` | CompleteForeclosurePaymentCommand | Verifies the signature, waives remaining EMIs, closes the loan. |
| `InitiateDisbursementCommandHandler` | InitiateDisbursementCommand | Submits a Razorpay Routes transfer and marks the loan `Active`. |
| `InitiateRefundCommandHandler` | InitiateRefundCommand | Calls `CreateRefundAsync` and records the refund on the payment. |

> ℹ️ Each handler now lives in its own file under `src/VelocityCredit.Application/Payments/Handlers/`. See [01 — Payments & Razorpay](../readiness/01_PAYMENTS_AND_RAZORPAY.md) for the complete design.

---

## 6. Recommended Pre-Testing Checklist

Before running manual tests, verify these items:

### Environment Setup

- [ ] .NET 10 SDK installed and verified
- [ ] Docker Desktop running
- [ ] Repository cloned and built: `dotnet build VelocityCredit.sln`
- [ ] Aspire app starts: `dotnet run --project src/VelocityCredit.AppHost`
- [ ] All three services (api, admin-api, web) show Running in Aspire Dashboard
- [ ] Database migrations applied manually before testing (run `dotnet ef database update` or equivalent — there is no auto-migration on startup)

### Configuration

- [ ] ONNX model files present in `AI/Models` directory (check startup logs)
- [ ] (Optional) OpenAI API key configured for full chatbot testing
- [ ] (Optional) Razorpay test keys configured for payment testing
- [ ] (Optional) Ollama installed for free local chatbot testing

### Data Setup

- [ ] Admin user exists (check `InitializationController` or seed data)
- [ ] At least one loan product exists (verify seeded loan products from the `SeedLoanProducts` migration, or add manually via DB seeding)
- [ ] Test user registered with borrower profile
- [ ] Sample CSV bank statement file prepared (see Document 2)

### Verify Core Flows

- [ ] Can register a new user
- [ ] Can login and get JWT token
- [ ] Can create borrower profile
- [ ] Can upload a CSV bank statement
- [ ] Financial statement is auto-generated
- [ ] Can access AI credit score endpoint
- [ ] Can send chatbot message
- [ ] Can create a loan application

---

## Feature Completeness Summary

```
Module              Implemented    Testable    Notes
─────────────────────────────────────────────────────────────────
Authentication       100%          100%       Fully testable
Borrower Profile     100%          100%       Fully testable
Log Analyzer         CSV only       80%       Missing XLSX/XLS/PDF parsers
Financial Statement  100%          100%       Auto-generated from parsed data
Income Analysis      100%          100%       Derived from financial statement
Expense Analysis     100%          100%       Derived from financial statement
Savings Analysis     100%          100%       Derived from financial statement
AI Credit Scoring    100%           90%       Requires ONNX model files
AI Financial Health  100%           90%       Requires ONNX model files
AI Recommendations   100%           90%       Requires ONNX model files
AI Anomaly Detection 100%           90%       Requires ONNX model files
AI Chatbot           100%           70%       Full test needs OpenAI/Ollama; FAQ fallback works
Loan Products        100%          100%       Public endpoints, no auth needed
Loan Applications    100%          100%       Full lifecycle testable
Document Upload      100%          100%       Upload works; no download
Payments             Stub           10%       All handlers are stubs
Auto-Debit           Stub           10%       Stub implementation
Foreclosure          Stub           10%       Stub implementation
Disbursement         Stub           10%       Stub implementation
Notifications        Logging only   30%       Logged to console; no real email
Admin Dashboard      100%          100%       Fully testable with admin credentials
Admin Lending        100%          100%       Full review workflow
Admin AI             100%          100%       Dashboard + overrides
Orchestration (CQRS) 100%          100%       MediatR pipeline connects all modules
```

---

**Previous:** [Document 4: Orchestration Flow & E2E Testing](04_ORCHESTRATION_AND_E2E_TESTING.md)

---

## Document Index

| # | Document | Content |
|---|----------|---------|
| 1 | [Prerequisites & Authentication](01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md) | Setup, registration, login, tokens, borrower profile, KYC |
| 2 | [Log Analyzer & Financial Statements](02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md) | CSV upload, parsing, financial statement, income/expense/savings |
| 3 | [AI Features & Chatbot](03_AI_FEATURES_AND_CHATBOT_TESTING.md) | Credit scoring, financial health, recommendations, anomaly, chatbot |
| 4 | [Orchestration & E2E Testing](04_ORCHESTRATION_AND_E2E_TESTING.md) | Full end-to-end flows, module connections, lending system |
| 5 | [Gap Analysis & Missing Features](05_GAP_ANALYSIS_AND_MISSING_FEATURES.md) | What's missing, stubs, limitations, workarounds |
