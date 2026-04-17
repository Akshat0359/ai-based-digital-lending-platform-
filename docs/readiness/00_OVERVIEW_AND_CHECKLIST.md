# 00 — Overview & Priority Checklist

> **Purpose:** Single-page snapshot of everything that must land before Velocity Credit is declared ready for manual testing as a prototype. Each bullet links to its own focused document in this folder.

---

## 🎯 Definition of "Ready for Manual Testing (Prototype)"

The prototype is considered testable when **every one of the following is true**:

1. A fresh clone can be started end-to-end (`dotnet run --project src/VelocityCredit.AppHost`) with a **seeded database** (admin user + loan products) without manual SQL.
2. A tester can register → login → complete KYC → upload a CSV statement → get a financial statement → get an AI credit score → apply for a loan → have an admin approve it → see disbursement + EMI schedule → execute a payment → see it reflected on the dashboard.
3. Every step above either works against a **real integration** (Razorpay test mode, OpenAI, SendGrid, etc.) **or** has a **documented workaround** that a tester can follow without writing code.
4. All admin workflows that appear in the Admin UI have at least a minimum viable handler (no stubs returning `Result.Failure(...)`) behind the buttons that the test plan clicks.

---

## 🚦 Priority Snapshot

### 🔴 P0 — Blocks core prototype flows

| # | Topic | Document |
|---|-------|----------|
| 1 | Payment handlers (9) are stubs returning `Result.Failure(...)` — Razorpay sandbox stub or real integration required | [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md) |
| 2 | Email/SMS delivery is log-only → password-reset + email-verify tokens unreachable for testers without reading logs | [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md) |
| 3 | Database migrations are not applied automatically on startup; admin user is not guaranteed to exist | [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md) |
| 4 | AI configuration + ONNX model files must be present and non-empty for all AI endpoints to succeed | [06 — AI Configuration Readiness](06_AI_AND_CONFIGURATION.md) |

### 🟡 P1 — Degrades the tester experience but has workarounds

| # | Topic | Document |
|---|-------|----------|
| 5 | Only CSV bank statements parse today; XLSX / XLS / PDF `ITransactionParser` implementations missing | [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) |
| 6 | Many Admin-API controllers still carry `TODO: dispatch … via MediatR` placeholders (dashboard stats, audit log, Phase-5 application review, disbursement retry, reconciliation, notifications retry, payment reconciliation) | [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md) |
| 7 | Uploaded documents cannot be downloaded/previewed from the UI — `DocumentsController` has no GET endpoint | [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) |
| 8 | KYC stays in `Submitted` until an admin approves it — admin approval flow must be fully wired through the Admin UI to unblock the loan-application path | [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md) |
| 9 | Chatbot plugins (`LoanProductPlugin`, `EligibilityPlugin`) and personalised plugins promised in the docs not yet implemented | [06 — AI Configuration Readiness](06_AI_AND_CONFIGURATION.md) |

### 🟢 P2 — Nice-to-have polish for a prototype

| # | Topic | Document |
|---|-------|----------|
| 10 | No Notifications UI page (only logged notifications) | [07 — UI Gaps](07_UI_GAPS.md) |
| 11 | Application tracker timeline page (`/my-loans/{id}/track`) not built | [07 — UI Gaps](07_UI_GAPS.md) |
| 12 | Token refresh in `TokenManager.cs` carries a `TODO` | [07 — UI Gaps](07_UI_GAPS.md) |
| 13 | `AuditLogArchiveJob` export-to-storage step is a TODO | [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md) |

---

## ✅ Exit Criteria for "Manual-Test Ready"

All items below must be **✅** before manual testing starts (see [08 — Manual Test Readiness Checklist](08_MANUAL_TEST_READINESS_CHECKLIST.md) for the full list):

- [ ] P0 #1–#4 resolved or covered by a written workaround.
- [x] All stubs in `PaymentCommandStubs.cs` either (a) call a real Razorpay test-mode client, or (b) replaced with an **explicit mock handler** that returns a success `Result` for prototype testing (feature-flagged). *(Done — file deleted; the 9 handlers call the Razorpay API via `IRazorpayService`. See [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md).)*
- [ ] `LoggingNotificationSender` is either replaced with a real sender **or** the prototype test plan documents how testers retrieve tokens from the logs / dev-only admin endpoint.
- [ ] On first startup, database is migrated and an admin + borrower test user are seeded deterministically.
- [ ] ONNX models are committed / fetched and verified at app start.
- [ ] Admin-UI buttons for dashboard stats, audit log, disbursement retry, reconciliation, notifications retry, and Phase-5 application review do **not** hit endpoints that return the "TODO" placeholder.
- [ ] Testing documents (`docs/testing/*`) still reflect reality after the above changes.

---

## 📌 Where in the code to look

| Concern | Key file(s) |
|---------|-------------|
| Payment handlers (formerly stubs) | `src/VelocityCredit.Application/Payments/Handlers/CreatePaymentOrderCommandHandler.cs` (and siblings); abstraction at `src/VelocityCredit.Application/Abstractions/IRazorpayService.cs`; implementation at `src/VelocityCredit.Infrastructure/Services/RazorpayService.cs` |
| Email delivery | `src/VelocityCredit.Infrastructure/DependencyInjection.cs` (LoggingNotificationSender), `src/VelocityCredit.Infrastructure/Authentication/AuthenticationService.cs` |
| Admin TODO handlers | `src/VelocityCredit.AdminApi/Controllers/Admin*Controller*.cs` |
| File parsers | `src/VelocityCredit.Infrastructure/Parsers/CsvTransactionParser.cs` (only one present) |
| Document download | `src/VelocityCredit.Api/Controllers/DocumentsController.cs` |
| AI models & options | `src/VelocityCredit.Infrastructure/AI/**`, `appsettings.json` `AI:` section |
| Seed / init | `src/VelocityCredit.AdminApi/Controllers/InitializationController.cs`, EF `SeedLoanProducts` migration |
| Token refresh TODO | `src/VelocityCredit.ApiClient/Authentication/Services/TokenManager.cs` |

---

**Previous:** [README](README.md) · **Next:** [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md)
