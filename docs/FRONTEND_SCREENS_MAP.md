# Velocity Credit — Frontend Screens Map

All 48 planned UI screens across 9 modules for the Velocity Credit digital lending platform.

> Screens marked 🔮 are part of the AI module and will be built in Phase 4.  
> Screens marked ✅ already exist in the codebase (Velocity Credit UI pages at `VelocityCredit.Ui/Pages`).  
> All other screens are 📋 Planned.

---

## Module 1: Authentication & Onboarding

*Build on existing `Login.razor` and `Register.razor`.*

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 1 | **Login** ✅ | `/login` | User login with email/password | Add "Forgot Password" link, "Remember me" toggle |
| 2 | **Register** ✅ | `/register` | New user registration | Add email/OTP verification step, T&C checkbox, progress stepper |
| 3 | **Forgot Password** 📋 | `/forgot-password` | Password reset request | Single email field, success confirmation state |
| 4 | **Reset Password** 📋 | `/reset-password/{token}` | Set new password via token link | Password strength meter, confirm field, success redirect |
| 5 | **Email Verification** 📋 | `/verify-email/{token}` | Confirm email address | Auto-verify on page load; show success or failure state |
| 6 | **KYC Onboarding** 📋 | `/onboarding/kyc` | Collect identity documents | Multi-step wizard: Personal Info → ID Upload (PAN/Aadhaar) → Address Proof → Selfie |

---

## Module 2: User Dashboard

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 7 | **Dashboard Home** 📋 | `/dashboard` | Central hub after login | Card layout: Credit Score gauge, Active Loans count, Next EMI Due (date + 1-click pay), Monthly Summary mini-chart, AI Tip (🔮), floating AI Chatbot icon |
| 8 | **Notifications Centre** 📋 | `/notifications` | All platform alerts | Grouped by type (Loan updates, Payments, AI Insights 🔮); read/unread states; mark-all-read button |

**Dashboard Cards:**
- 💰 Available Credit Limit — with "Apply Now" CTA
- 📊 Credit Health Score — circular gauge (AI-generated 🔮)
- 📅 Next EMI Due — date, amount, one-click Pay button
- 📈 Monthly Financial Summary — mini bar chart (income vs expenses)
- 🤖 AI Insight Tip — rotating personalised tips (🔮)
- 💬 Chat with AI Assistant — floating bottom-right widget (🔮)

---

## Module 3: Loan Application Journey

The most critical user flow — designed as a **multi-step wizard** with a top progress bar.

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 9 | **Loan Products Catalogue** 📋 | `/loans` | Browse available loan types | Card grid: Personal, Business, Education, Emergency. Each card: interest rate, tenure range, max amount, "Apply" CTA |
| 10 | **Loan Calculator** 📋 | `/loans/calculator` | Estimate EMI before applying | Sliders for amount & tenure, real-time EMI calculation, total interest payable, comparison table |
| 11 | **Apply — Step 1: Personal Info** 📋 | `/loans/apply/personal-info` | Personal & employment details | Pre-fill from profile; employment type toggle (Salaried / Self-employed / Business); inline validation |
| 12 | **Apply — Step 2: Financial Info** 📋 | `/loans/apply/financial-info` | Income, expenses & bank details | Monthly income, existing EMI obligations, bank account (for Razorpay disbursement), optional bank statement upload |
| 13 | **Apply — Step 3: Documents** 📋 | `/loans/apply/documents` | Upload supporting documents | Drag-and-drop zones: Salary Slips, Bank Statements, ID Proof, Address Proof. File preview and delete. Format hints (PDF/JPG/PNG, max 5 MB) |
| 14 | **Apply — Step 4: Review** 📋 | `/loans/apply/review` | Review all data before submission | Summary cards per section with edit links. Consent checkboxes. e-Sign area. "Submit Application" CTA |
| 15 | **Application Submitted** 📋 | `/loans/apply/success` | Confirmation page | Animated ✅, Application ID displayed prominently, expected review timeline, "Track Application" button |

**Wizard Progress Bar States:**
```
● Personal Info  →  ● Financial Info  →  ● Documents  →  ● Review  →  ○ Submitted
```

---

## Module 4: Loan Management

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 16 | **My Loans** 📋 | `/my-loans` | All loan applications and active loans | Tabs: Active / Pending / Closed. Status chips: Approved, Disbursed, Rejected, Under Review |
| 17 | **Loan Detail** 📋 | `/my-loans/{loanId}` | Full details for a specific loan | Accordion sections: Summary, Repayment Schedule, Payment History, Documents, AI Assessment (🔮) |
| 18 | **Repayment Schedule** 📋 | `/my-loans/{loanId}/schedule` | Month-by-month EMI breakdown | Sortable table: EMI number, Due Date, EMI Amount, Principal, Interest, Balance. Overdue rows highlighted in red |
| 19 | **Application Tracker** 📋 | `/my-loans/{loanId}/track` | Visual status timeline | Vertical timeline: Applied → Under Review → AI Analysis (🔮) → Approved → Disbursed → Active |

---

## Module 5: Razorpay Payment Integration

| # | Screen | Route | Purpose | Razorpay Feature |
|---|--------|-------|---------|-----------------|
| 20 | **Pay EMI** 📋 | `/payments/pay-emi/{loanId}` | One-click EMI payment | Razorpay Checkout JS (popup overlay — not a redirect) |
| 21 | **Payment Methods** 📋 | `/payments/methods` | Manage saved payment instruments | Razorpay saved cards/UPI/bank accounts; set default; delete |
| 22 | **Payment History** 📋 | `/payments/history` | All past transactions | Filterable table: Date, Amount, Loan, Status (Success/Failed/Pending); download PDF receipt |
| 23 | **Payment Success** 📋 | `/payments/success` | Post-payment confirmation | Amount paid, Razorpay Transaction ID, remaining loan balance, download receipt link |
| 24 | **Payment Failed** 📋 | `/payments/failed` | Payment failure handling | Error reason (user-friendly), Retry button, alternative payment method suggestions, support contact |
| 25 | **Auto-Debit Setup** 📋 | `/payments/auto-debit` | Set up recurring mandate | Explain benefits, select bank/UPI, authorise via Razorpay Subscriptions; manage active mandates |
| 26 | **Disbursement Status** 📋 | `/payments/disbursement/{loanId}` | Track loan fund transfer | Approved amount, masked bank details, transfer status, expected date, UTR number |

### Razorpay UX Flow

```
┌─────────────────┐     ┌────────────────────┐     ┌──────────────────┐
│   Pay EMI        │────▶│  Razorpay Checkout  │────▶│  Success / Fail  │
│   Screen         │     │  Popup (UPI/Card/   │     │  Confirmation    │
│  (pre-filled)    │     │  Bank/Wallets)       │     │  Page            │
└─────────────────┘     └────────────────────┘     └──────────────────┘
                                   │
                         ┌─────────▼──────────┐
                         │  Webhook Callback   │  ← Server-side HMAC
                         │  /payments/webhook  │    verification
                         └─────────────────────┘
                                   │
                         ┌─────────▼──────────┐
                         │  Update EMI Status  │
                         │  in SQL Server      │
                         └─────────────────────┘
```

### Razorpay UX Checklist

| Touchpoint | Razorpay Feature | UX Detail |
|------------|----------------|-----------|
| EMI Payment | Razorpay Checkout (Standard) | Pre-fill amount, email, phone. Popup overlay — no page redirect |
| Auto-Debit | Razorpay Subscriptions API | User authorises once; show "Autopay Active ✅" badge thereafter |
| Loan Disbursement | Razorpay Routes / Fund Transfer | Admin-triggered; user sees real-time UTR tracking |
| Payment Retry | Razorpay Retry Logic | Auto-retry failed UPI; show clear error + "Try Another Method" CTA |
| Refund | Razorpay Refunds API | Admin-initiated; user receives "Refund Processed" notification |
| Receipts | Razorpay Invoices | Auto-generate downloadable PDF receipt for every successful payment |
| Webhook Handling | Server-side callback | Verify `payment.captured`; update EMI/loan status; send SMS/email |

---

## Module 6: Log Analyzer & Smart Financial Statement

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 27 | **Upload Transaction Log** 📋 | `/analytics/upload` | Upload bank statement or transaction export | Drag-and-drop area; supported format badges (CSV, XLS, XLSX, PDF); upload progress bar; sample file download |
| 28 | **Transaction Viewer** 📋 | `/analytics/transactions` | View parsed and categorised transactions | Sortable/filterable data grid: Date, Description, Amount, Category (auto-tagged), Type (Credit/Debit) |
| 29 | **Smart Financial Statement** 📋 | `/analytics/statement` | AI-assisted financial overview dashboard | Sections: Income Summary (pie), Expense Categories (bar), Monthly Trend (line), Savings Rate gauge |
| 30 | **Income Analysis** 📋 | `/analytics/income` | Deep-dive income breakdown | Sources pie chart, monthly income trend line, income stability score, projected income |
| 31 | **Expense Analysis** 📋 | `/analytics/expenses` | Categorised expense breakdown | Categories: Rent, Food, EMIs, Shopping, Utilities, etc. Month-over-month comparison, budget vs actual |
| 32 | **Savings Analysis** 📋 | `/analytics/savings` | Savings insights and recommendations | Monthly savings trend, savings-to-income ratio, actionable saving recommendations |

---

## Module 7: AI Features 🔮

> All screens in this module are **Future** (Phase 4). Marked 🔮 throughout.

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 33 | **AI Credit Assessment** 🔮 | `/ai/credit-score` | AI-generated creditworthiness score | Gauge chart (0–1000), risk factors list, improvement suggestions, comparison with average applicant |
| 34 | **AI Loan Recommendations** 🔮 | `/ai/recommendations` | Personalised loan suggestions | Based on financial analysis: recommended amount, tenure, rate, approval probability % |
| 35 | **AI Chatbot Widget** 🔮 | *(floating, all pages)* | Conversational assistant entry point | Bottom-right floating icon; opens slide-in panel. Always accessible |
| 36 | **AI Chatbot Full Page** 🔮 | `/ai/chat` | Extended chat interface | Full-screen chat: history, suggested questions, file sharing, escalate-to-human option |
| 37 | **AI Financial Insights** 🔮 | `/ai/insights` | Proactive AI-generated insight feed | Card feed: "Your spending increased 20%", "You qualify for a lower rate", "EMI due in 3 days" |

**Implementation notes** (suggestions, not finalised):
- Chatbot requires an API key (OpenAI / Azure OpenAI). Consider Semantic Kernel SDK for orchestration and tool calling (loan status, EMI queries, etc.)
- Credit scoring could use ML.NET for in-process inference or delegate to an external API
- Financial insights could start with rule-based triggers and evolve to ML-powered anomaly detection

---

## Module 8: Profile & Settings

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 38 | **User Profile** 📋 | `/profile` | View and edit personal information | Avatar upload, editable fields, KYC status badge, linked bank accounts section |
| 39 | **Security Settings** 📋 | `/settings/security` | Password, 2FA, and session management | Change password form, enable/disable 2FA (TOTP), active sessions list with revoke option |
| 40 | **Notification Preferences** 📋 | `/settings/notifications` | Manage alert channels and types | Toggle switches per channel (Email, SMS, Push) for each event type (Payment Due, Loan Update, AI Tips 🔮) |
| 41 | **Document Vault** 📋 | `/profile/documents` | Manage all uploaded documents | Categorised grid: ID Proofs, Financial Docs, Loan Agreements. Preview, download, re-upload, expiry alerts |

---

## Module 9: Admin Panel

*Building on the existing `VelocityCredit.AdminApi`.*

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 42 | **Admin Dashboard** 📋 | `/admin` | Platform metrics overview | KPI cards: Total Users, Active Loans, Disbursement Volume, Default Rate. Revenue trend chart |
| 43 | **Applications Queue** 📋 | `/admin/applications` | Review pending loan applications | Filterable table: Status, Submitted Date, Requested Amount, AI Risk Score 🔮. Click to review |
| 44 | **Application Review** 📋 | `/admin/applications/{id}` | Approve or reject a loan application | Side-by-side view: Applicant Info + AI Assessment (🔮) + Documents. Action buttons: Approve / Reject / Request More Info |
| 45 | **User Management** 📋 | `/admin/users` | Manage all registered users | Searchable table: Name, Email, KYC Status, Active Loans count, Risk Level |
| 46 | **AI Model Dashboard** 🔮 | `/admin/ai-dashboard` | Monitor AI model performance | Model accuracy metrics, approval rate, default prediction accuracy, retraining status |
| 47 | **Razorpay Reconciliation** 📋 | `/admin/payments` | Match payments to EMIs | Flag mismatches, initiate refunds, download settlement reports |
| 48 | **Log Analyzer Admin** 📋 | `/admin/log-analysis` | System-wide analytics admin view | Aggregate financial insights across all users, fraud detection flags, anomaly alerts |

---

## Complete User Flow Diagram

```
                            ┌─────────────────┐
                            │   Landing Page   │
                            │  (Index.razor ✅) │
                            └────────┬────────┘
                                     │
                      ┌──────────────┼──────────────┐
                      ▼              ▼              ▼
                ┌──────────┐  ┌──────────┐  ┌──────────────┐
                │  Login   │  │ Register │  │ Loan         │
                │    ✅    │  │    ✅    │  │ Calculator   │
                └────┬─────┘  └────┬─────┘  └──────────────┘
                     │             │
                     │    ┌────────▼────────┐
                     │    │  KYC Onboarding  │
                     │    │    (Planned)     │
                     │    └────────┬────────┘
                     │             │
                     └──────┬──────┘
                            ▼
                ┌───────────────────────────┐
                │         DASHBOARD          │
                │  Credit Score | EMI Due    │
                │  Active Loans | AI Tips 🔮 │
                └────┬────────┬──────┬──────┘
                     │        │      │
       ┌─────────────┘        │      └──────────────┐
       ▼                      ▼                     ▼
┌──────────┐         ┌─────────────┐        ┌───────────────┐
│  Apply   │         │   My Loans  │        │  Analytics    │
│  Loan    │         │  (Manage)   │        │  Log Analyzer │
│ (Wizard) │         └──────┬──────┘        └───────┬───────┘
└────┬─────┘                │                       │
     │              ┌───────▼──────┐        ┌───────▼───────┐
     ▼              │  Pay EMI     │        │ Smart         │
┌──────────┐        │  (Razorpay)  │        │ Statement     │
│Approved  │        └──────────────┘        └───────────────┘
│→ Disburse│
└──────────┘

                    AI Features 🔮 (Phase 4)
                    ├── Credit Assessment
                    ├── Loan Recommendations
                    ├── Chatbot Widget (all pages)
                    └── Financial Insights
```

---

## Summary

| Module | Screens | Priority | Phase |
|--------|---------|----------|-------|
| Authentication & Onboarding | 6 | 🔴 Critical | Phase 2 |
| Dashboard | 2 | 🔴 Critical | Phase 2 |
| Loan Application Journey | 7 | 🔴 Critical | Phase 2 |
| Loan Management | 4 | 🔴 Critical | Phase 2 |
| Razorpay Payments | 7 | 🔴 Critical | Phase 3 |
| Log Analyzer & Smart Statement | 6 | 🟡 High | Phase 3 |
| AI Features | 5 | 🟡 High | Phase 4 🔮 |
| Profile & Settings | 4 | 🟢 Medium | Phase 6 |
| Admin Panel | 7 | 🟡 High | Phase 5 |
| **Total** | **48** | | |

---

## Related Documentation

- [Project Roadmap](PROJECT_ROADMAP.md) — Phased delivery plan with domain entities and backend requirements
- [System Architecture Overview](SYSTEM_ARCHITECTURE_OVERVIEW.md) — Module architecture and data flows
- [Development Guide](DEVELOPMENT_GUIDE.md) — How to add new Blazor pages and API handlers

---

**Last Updated**: 2026-04-12  
**Maintained by**: Velocity Credit Development Team
