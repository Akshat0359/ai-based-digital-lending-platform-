# VelocityCredit — Manual Testing Guide

Comprehensive step-by-step manual testing documentation for the VelocityCredit digital lending platform, covering log analysis, financial statements, AI features, chatbot, and the full lending system with orchestration-based design.

---

## Documents

| # | Document | Description |
|---|----------|-------------|
| 1 | [Prerequisites & Authentication](01_PREREQUISITES_AND_AUTHENTICATION_TESTING.md) | Environment setup, starting the app, user registration, login, JWT tokens, borrower profile creation, and KYC submission |
| 2 | [Log Analyzer & Financial Statements](02_LOG_ANALYZER_AND_FINANCIAL_STATEMENTS_TESTING.md) | Sample CSV preparation, bank statement upload, transaction parsing, financial statement generation, income/expense/savings analysis, category overrides |
| 3 | [AI Features & Chatbot](03_AI_FEATURES_AND_CHATBOT_TESTING.md) | AI configuration, credit scoring, financial health, loan recommendations, anomaly detection, AI chatbot (OpenAI/Ollama/fallback), admin AI dashboard |
| 4 | [Orchestration & E2E Testing](04_ORCHESTRATION_AND_E2E_TESTING.md) | Module connections, full end-to-end flows (registration → loan approval), lending system lifecycle, admin workflows, chatbot-to-application flow |
| 5 | [Gap Analysis & Missing Features](05_GAP_ANALYSIS_AND_MISSING_FEATURES.md) | What's implemented vs. missing, stub implementations, configuration requirements, testing limitations, workarounds, pre-testing checklist |

> 📋 **Before you start:** Check [`docs/readiness/`](../readiness/README.md) — a split set of documents describing every remaining item to implement before the prototype is considered manual-testing-ready, organised by priority, with a consolidated go/no-go checklist in [`08_MANUAL_TEST_READINESS_CHECKLIST.md`](../readiness/08_MANUAL_TEST_READINESS_CHECKLIST.md).

---

## Quick Start

1. **Read Document 1** — set up your environment and register/login
2. **Read Document 2** — upload a bank statement and verify financial analysis
3. **Read Document 3** — test AI features and chatbot
4. **Read Document 4** — run the full end-to-end orchestration tests
5. **Read Document 5** — understand gaps and limitations before testing

---

## Testing Order (Recommended)

Follow this sequence for the most efficient testing:

```
1. Start the app (Document 1, Section 2)
2. Register + Login (Document 1, Sections 4-5)
3. Create Borrower Profile + Submit KYC (Document 1, Section 8)
4. Upload Bank Statement CSV (Document 2, Section 3)
5. Verify Financial Statement (Document 2, Section 6)
6. Test AI Credit Score (Document 3, Section 3)
7. Test AI Chatbot (Document 3, Section 7)
8. Browse Loan Products + Check Eligibility (Document 4, Section 9)
9. Create Loan Application (Document 4, Section 5)
10. Admin Review + Approve (Document 4, Section 5)
11. View Loan + Dashboard (Document 4, Section 6)
```
