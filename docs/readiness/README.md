# Manual-Testing Readiness 📋

This folder captures **every remaining item that must be addressed** before Velocity Credit can be declared ready for manual testing as a prototype.

The content is deliberately split across several short, single-concern documents so each gap (and its workaround) can be reviewed or closed in isolation.

> **Target outcome:** A tester running the application locally (via Aspire) can exercise every core business flow — registration → KYC → statement upload → financial analysis → AI scoring → loan application → admin review/approval → disbursement → EMI payment → dashboard — either with real integrations or with a documented workaround.

---

## 📑 Documents

| # | Document | Scope |
|---|----------|-------|
| 00 | [Overview & Priority Checklist](00_OVERVIEW_AND_CHECKLIST.md) | Executive summary of the remaining work, grouped by priority (P0/P1/P2) |
| 01 | [Payments & Razorpay](01_PAYMENTS_AND_RAZORPAY.md) | 9 stub payment/auto-debit/foreclosure/disbursement/refund handlers + Razorpay configuration |
| 02 | [Notifications & Email](02_NOTIFICATIONS_AND_EMAIL.md) | `LoggingNotificationSender`, password-reset token delivery, email verification token delivery |
| 03 | [File Parsers & Document Download](03_FILE_PARSERS_AND_DOCUMENTS.md) | Missing XLSX/XLS/PDF `ITransactionParser` implementations + document download/view endpoint |
| 04 | [Admin TODO Handlers](04_ADMIN_TODO_HANDLERS.md) | Admin dashboard stats, audit log queries, Phase-5 application review endpoints, disbursement retry, reconciliation, notifications retry, payment reconciliation |
| 05 | [Initialization & Seed Data](05_INITIALIZATION_AND_SEED_DATA.md) | Auto-migration on startup, admin-user seeding, KYC admin-approval flow verification |
| 06 | [AI Configuration Readiness](06_AI_AND_CONFIGURATION.md) | ONNX model presence, OpenAI key wiring, outstanding Phase-4 chatbot plugin gaps, AI dashboard live counts |
| 07 | [UI Gaps](07_UI_GAPS.md) | Notifications UI, application tracker timeline, document viewer page, token-refresh polish |
| 08 | [Manual Test Readiness Checklist](08_MANUAL_TEST_READINESS_CHECKLIST.md) | Consolidated go/no-go checklist used as the final sign-off gate |

---

## 🔗 How this set relates to other docs

- [`docs/testing/`](../testing/README.md) — **how** to manually test each implemented feature (step-by-step scripts).
- [`docs/gap-analysis/`](../gap-analysis/GAP_00_EXECUTIVE_SUMMARY.md) — deeper, implementation-focused gap analysis for the AI + analytics pipelines; referenced heavily by docs 01, 03 and 06 of this folder.
- [`docs/status/PROGRESS.md`](../status/PROGRESS.md) — historical progress log per sub-phase.
- [`docs/PROJECT_ROADMAP.md`](../PROJECT_ROADMAP.md) — forward-looking roadmap; the items in this folder are the **prototype slice** of that roadmap.

---

## 🧭 Reading order

1. Start with **[00 — Overview & Priority Checklist](00_OVERVIEW_AND_CHECKLIST.md)** to see the big picture.
2. Drill into any priority-0 document that applies to the flow you want to test.
3. Use **[08 — Manual Test Readiness Checklist](08_MANUAL_TEST_READINESS_CHECKLIST.md)** as the final gate before kicking off a manual test cycle.

---

**Last Updated:** 2026-04-17
**Maintained by:** Velocity Credit Development Team
