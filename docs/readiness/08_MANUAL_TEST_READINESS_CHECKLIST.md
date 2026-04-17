# 08 — Manual Test Readiness Checklist

> **Purpose:** The single go/no-go checklist a release manager runs through before kicking off a manual-testing cycle on the prototype. Every ❌ should be either resolved or explicitly waived (linked to an issue) before testing starts.

---

## 1. Environment

- [ ] .NET 10 SDK installed (`dotnet --version` ≥ 10.0)
- [ ] Docker Desktop running (required for the Aspire SQL Server container)
- [ ] Repo clones and builds cleanly: `dotnet build VelocityCredit.sln` → 0 errors
- [ ] All existing tests pass: `dotnet test` completes successfully (refer to CI for the current expected pass count rather than embedding it here)
- [ ] Aspire boots: `dotnet run --project src/VelocityCredit.AppHost` → Aspire dashboard reachable (typically http://localhost:15001 — check the Aspire host console output for the actual port if 15001 is in use)

---

## 2. Database & Seed Data — see [05 — Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md)

- [ ] Migrations applied (auto or manual via `dotnet ef database update`)
- [ ] At least one `LoanProduct` exists per type (`Personal`, `Business`, `Education`, `Emergency`)
- [ ] Admin user `admin@velocitycredit.com` / `Admin@12345` can log in
- [ ] (Optional) Test borrower `tester@velocitycredit.com` / `Tester@12345` available with KYC already `Verified`

---

## 3. AI — see [06 — AI Configuration Readiness](06_AI_AND_CONFIGURATION.md)

- [ ] All 4 ONNX model files present in `AI/Models/` and loaded by `AiModelWarmupService` at startup (check Aspire logs)
- [ ] `AI:OpenAI:ApiKey` set via User Secrets (or accept FAQ-only chatbot as a documented limitation)
- [ ] `gpt-5.4-nano` is the default `ModelId` for both Chatbot and Transaction Categorization
- [ ] `/health/ai` returns `Healthy` (once health check is implemented) **or** the Aspire dashboard shows no startup errors from AI services

---

## 4. Payments — see [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md)

Choose **one** of:

- [ ] **Real Razorpay test mode** — `Razorpay:KeyId`, `KeySecret`, `WebhookSecret` configured. *(The 9 payment handlers are no longer stubs — they call `IRazorpayService` directly; see [01 — Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md).)*
- [ ] **Fake client** — `Razorpay:UseFakeClient = true`, `FakeRazorpayService` registered, all 9 handlers return success via the fake; behaviour clearly flagged in the testing report.

Regardless of choice:

- [ ] `Payment.RazorpayPaymentId` has a unique DB index.
- [ ] Webhook signature verification unit-tested.

---

## 5. Notifications & Email — see [02 — Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md)

Choose **one** of:

- [ ] **Real provider** — `SendGrid:ApiKey` set + `SendGridEmailSender` registered.
- [ ] **File-system email** — `Email:Provider = "FileSystem"`, emails written to `./logs/emails/*.eml`.
- [ ] **Log-only fallback** — tester plan tells reviewers exactly how to read tokens from Aspire logs.

---

## 6. File Parsers & Documents — see [03 — File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md)

- [ ] CSV bank-statement upload end-to-end works with a sample HDFC/SBI/ICICI file.
- [ ] (Optional for prototype) XLSX/XLS upload works with `ExcelTransactionParser`.
- [ ] Either `GET /documents/{id}/download` shipped, or the testing doc tells reviewers not to expect document preview.

---

## 7. Admin Surface — see [04 — Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md)

- [ ] Every admin UI button in scope for the test plan reaches a real handler — **no** `TODO: dispatch … via MediatR` code path is executed in the test plan.
- [ ] Buttons/tabs that are intentionally deferred show a "Coming soon" badge.

---

## 8. UI — see [07 — UI Gaps](07_UI_GAPS.md)

- [ ] No page in the authenticated nav menu 404s.
- [ ] Token expiry handled: either silent refresh works, or sessions are short enough for a single test run.
- [ ] Notifications / application tracker / document viewer — shipped or explicitly out-of-scope in the testing doc.

---

## 9. Documentation

- [ ] `docs/testing/05_GAP_ANALYSIS_AND_MISSING_FEATURES.md` updated to match the above reality.
- [ ] `docs/testing/README.md` links to `docs/readiness/`.
- [ ] `docs/readiness/00_OVERVIEW_AND_CHECKLIST.md` → all items either ✅ resolved or ❌ waived with a linked issue.

---

## 10. Go / No-Go

| Category | Go? |
|----------|-----|
| Environment | ☐ |
| Database & Seed | ☐ |
| AI | ☐ |
| Payments | ☐ |
| Notifications | ☐ |
| File Parsers / Documents | ☐ |
| Admin Surface | ☐ |
| UI | ☐ |
| Documentation | ☐ |

**Manual testing may start only when every row above is ☑.**

---

**Previous:** [07 — UI Gaps](07_UI_GAPS.md) · **Back to:** [README](README.md)
