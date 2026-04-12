# Velocity Credit — Project Roadmap

> **Note**: The codebase uses `Archu.*` namespaces (inherited from the foundational architecture). These will be refactored to `VelocityCredit.*` in a future update.

---

## Overview

Velocity Credit is a complete digital lending platform built on .NET Clean Architecture. The platform covers the full lending lifecycle: user onboarding → loan application → AI-powered credit assessment → Razorpay payment integration → intelligent log analyzer → smart financial statements.

This roadmap outlines the 6-phase delivery plan from the existing foundational codebase through to a fully operational lending system.

---

## Phase 1: Foundation ✅ (Complete)

The existing codebase provides a solid, production-ready foundation:

- ✅ Clean Architecture setup (Domain / Application / Infrastructure / API)
- ✅ JWT Authentication (Login / Register)
- ✅ Role-based Authorization (User, Manager, Administrator)
- ✅ CRUD foundation (Products — will become Loan Products)
- ✅ Admin API (`Archu.AdminApi`)
- ✅ .NET Aspire orchestration (AppHost, ServiceDefaults)
- ✅ Blazor WebAssembly frontend with MudBlazor
- ✅ Optimistic concurrency control (SQL Server `rowversion`)
- ✅ Soft delete and audit tracking
- ✅ Scalar (OpenAPI) interactive API docs
- ✅ Unit, integration, API client, and UI test projects

**Existing Blazor pages**: `Login.razor`, `Register.razor`, `Products.razor`, `Index.razor`, `FetchData.razor`, `Counter.razor`

---

## Phase 2: Core Lending System 🔨 (In Progress)

### 2.1 Domain Entities

Add lending domain entities to `Archu.Domain`:

| Entity | Key Properties |
|--------|---------------|
| `LoanProduct` | Type, InterestRate, MinAmount, MaxAmount, MinTenure, MaxTenure |
| `LoanApplication` | ApplicantId, LoanProductId, RequestedAmount, Tenure, Status, SubmittedAt |
| `Loan` | ApplicationId, DisbursedAmount, DisbursedAt, Status, ClosedAt |
| `Borrower` | UserId, PanNumber, AadhaarNumber, CibilScore, EmploymentType |
| `EMI` | LoanId, DueDate, Amount, PrincipalComponent, InterestComponent, Status |
| `Payment` | EMIId, PaidAt, Amount, RazorpayPaymentId, Status |
| `Document` | OwnerId, Type, FileName, StoragePath, VerificationStatus |
| `Guarantor` | LoanApplicationId, Name, Relationship, IncomeDetails |

**Enums**: `LoanStatus`, `LoanType`, `PaymentStatus`, `EmploymentType`, `DocumentType`, `ApplicationStatus`

### 2.2 Loan Application Flow (7 screens)

Multi-step wizard with a top progress bar — the core user journey:

| Step | Route | Screen |
|------|-------|--------|
| 0 | `/loans` | Loan Products Catalogue |
| 0b | `/loans/calculator` | Loan EMI Calculator |
| 1 | `/loans/apply/personal-info` | Personal & Employment Details |
| 2 | `/loans/apply/financial-info` | Income, Expenses & Bank Details |
| 3 | `/loans/apply/documents` | Document Upload (drag-and-drop) |
| 4 | `/loans/apply/review` | Review, Consent & e-Sign |
| 5 | `/loans/apply/success` | Confirmation + Application ID |

### 2.3 Loan Management (4 screens)

| Route | Screen |
|-------|--------|
| `/my-loans` | My Loans (Active / Pending / Closed tabs) |
| `/my-loans/{loanId}` | Loan Detail (accordion: Summary, Schedule, Payments, Documents, AI Assessment) |
| `/my-loans/{loanId}/schedule` | Repayment Schedule table |
| `/my-loans/{loanId}/track` | Application Tracker timeline |

### 2.4 Enhanced Authentication (6 screens)

Extending existing `Login.razor` and `Register.razor`:

| Route | Screen |
|-------|--------|
| `/login` | Login *(exists — enhance with "Forgot Password" link)* |
| `/register` | Register *(exists — add OTP/email verification step)* |
| `/forgot-password` | Password Reset Request |
| `/reset-password/{token}` | Set New Password |
| `/verify-email/{token}` | Email Verification |
| `/onboarding/kyc` | KYC Onboarding Wizard (PAN, Aadhaar, address, selfie) |

### 2.5 Dashboard (2 screens)

| Route | Screen |
|-------|--------|
| `/dashboard` | Dashboard Home (Credit Score, Active Loans, EMI Due, Financial Summary) |
| `/notifications` | Notifications Centre (grouped, read/unread states) |

---

## Phase 3: Payments & Financial Analysis 🟡 (Planned)

### 3.1 Razorpay Integration (7 screens)

| Route | Screen | Razorpay Feature |
|-------|--------|-----------------|
| `/payments/pay-emi/{loanId}` | Pay EMI | Razorpay Checkout (popup overlay) |
| `/payments/methods` | Payment Methods | Saved cards/UPI via Razorpay |
| `/payments/history` | Payment History | Downloadable receipts |
| `/payments/success` | Payment Success | Transaction confirmation |
| `/payments/failed` | Payment Failed | Retry + alternatives |
| `/payments/auto-debit` | Auto-Debit Setup | Razorpay Subscriptions |
| `/payments/disbursement/{loanId}` | Disbursement Status | Razorpay Routes / Fund Transfer |

**Backend requirements:**
- Server-side Razorpay SDK integration in `Archu.Infrastructure`
- Webhook endpoint for `payment.captured`, `payment.failed`, `subscription.charged`
- Razorpay signature verification middleware
- EMI status update on successful payment

### 3.2 Log Analyzer & Smart Financial Statement (6 screens)

| Route | Screen |
|-------|--------|
| `/analytics/upload` | Upload Transaction Log (CSV, XLS, PDF) |
| `/analytics/transactions` | Transaction Log Viewer (parsed, categorised data grid) |
| `/analytics/statement` | Smart Financial Statement (income, expenses, savings dashboard) |
| `/analytics/income` | Income Analysis (sources, trends, stability score) |
| `/analytics/expenses` | Expense Analysis (categories, month-over-month comparison) |
| `/analytics/savings` | Savings Analysis (rate, trends, recommendations) |

**Backend requirements:**
- File upload endpoint in `Archu.Api`
- CSV parsing: CsvHelper
- XLS parsing: EPPlus
- PDF parsing: iTextSharp or PdfPig
- Transaction categorisation: rule-based engine initially
- Financial statement aggregation service in `Archu.Application`

> Transaction categorisation can start with a rule-based approach and evolve to AI-powered classification in Phase 4.

---

## Phase 4: AI Features 🔮 (Future — Not Yet Designed)

> All items in this phase are marked **Future**. Implementation approaches are suggested but not finalised.

### 4.1 AI Credit Assessment

- AI-generated creditworthiness score displayed as a gauge chart
- Risk factor breakdown and improvement suggestions
- Integration with loan application review workflow
- **Possible approaches**:
  - ML.NET for in-process inference (no external dependency)
  - Azure AI / Azure Machine Learning for hosted models
  - External credit scoring API (e.g., CRIF, Experian)

### 4.2 AI Loan Recommendations

- Personalised loan product suggestions based on financial analysis from Phase 3
- Approval probability estimation shown to applicants
- **Possible approaches**:
  - Rule-based engine initially (loan amount < income × multiplier, etc.)
  - ML model trained on historical application outcomes later

### 4.3 AI Chatbot

- Conversational assistant: floating widget (all pages) + full-page view (`/ai/chat`)
- Use cases: FAQ, loan status check, payment help, financial tips
- **Requires**: API key (OpenAI / Azure OpenAI / similar provider)
- **Possible approaches**:
  - Azure OpenAI Service with Semantic Kernel SDK for orchestration
  - Streaming responses for better UX
  - Tool calling for live loan status / EMI data queries

### 4.4 AI Financial Insights

- Proactive insights feed on dashboard and `/ai/insights`
- Spending pattern detection, rate optimisation suggestions, EMI reminders
- **Possible approaches**:
  - Anomaly detection on transaction history (ML.NET AnomalyDetection)
  - Trend analysis microservice (Python + FastAPI, called via HTTP from .NET)
  - Simple rule-based triggers as a starting point

---

## Phase 5: Admin Panel Enhancement 🟡 (Planned)

Building on the existing `Archu.AdminApi`:

### 5.1 Admin Screens (7 screens)

| Route | Screen |
|-------|--------|
| `/admin` | Admin Dashboard (metrics, charts, KPIs) |
| `/admin/applications` | Loan Applications Queue (filterable) |
| `/admin/applications/{id}` | Application Review (approve/reject + AI assessment side-by-side) |
| `/admin/users` | User Management (search, KYC status, risk level) |
| `/admin/ai-dashboard` | AI Model Dashboard (accuracy, approval rate, retraining) 🔮 |
| `/admin/payments` | Razorpay Reconciliation (match payments to EMIs, refunds) |
| `/admin/log-analysis` | Log Analyzer Admin View (aggregate insights, fraud flags) |

---

## Phase 6: Profile & Settings 🟢 (Planned)

| Route | Screen |
|-------|--------|
| `/profile` | User Profile (avatar, editable fields, KYC status, bank accounts) |
| `/settings/security` | Security Settings (password change, 2FA, session management) |
| `/settings/notifications` | Notification Preferences (email, SMS, push toggles per event type) |
| `/profile/documents` | Document Vault (categorised grid, preview, download, re-upload) |

---

## Complete Screen Map (48 screens)

| # | Module | Screen | Route | Status |
|---|--------|--------|-------|--------|
| 1 | Auth | Login | `/login` | ✅ Exists |
| 2 | Auth | Register | `/register` | ✅ Exists |
| 3 | Auth | Forgot Password | `/forgot-password` | 📋 Planned |
| 4 | Auth | Reset Password | `/reset-password/{token}` | 📋 Planned |
| 5 | Auth | Email Verification | `/verify-email/{token}` | 📋 Planned |
| 6 | Auth | KYC Onboarding | `/onboarding/kyc` | 📋 Planned |
| 7 | Dashboard | Dashboard Home | `/dashboard` | 📋 Planned |
| 8 | Dashboard | Notifications | `/notifications` | 📋 Planned |
| 9 | Loans | Loan Products | `/loans` | 📋 Planned |
| 10 | Loans | Loan Calculator | `/loans/calculator` | 📋 Planned |
| 11 | Loans | Apply — Personal Info | `/loans/apply/personal-info` | 📋 Planned |
| 12 | Loans | Apply — Financial Info | `/loans/apply/financial-info` | 📋 Planned |
| 13 | Loans | Apply — Documents | `/loans/apply/documents` | 📋 Planned |
| 14 | Loans | Apply — Review | `/loans/apply/review` | 📋 Planned |
| 15 | Loans | Apply — Success | `/loans/apply/success` | 📋 Planned |
| 16 | Loan Mgmt | My Loans | `/my-loans` | 📋 Planned |
| 17 | Loan Mgmt | Loan Detail | `/my-loans/{loanId}` | 📋 Planned |
| 18 | Loan Mgmt | Repayment Schedule | `/my-loans/{loanId}/schedule` | 📋 Planned |
| 19 | Loan Mgmt | Loan Tracker | `/my-loans/{loanId}/track` | 📋 Planned |
| 20 | Payments | Pay EMI | `/payments/pay-emi/{loanId}` | 📋 Planned |
| 21 | Payments | Payment Methods | `/payments/methods` | 📋 Planned |
| 22 | Payments | Payment History | `/payments/history` | 📋 Planned |
| 23 | Payments | Payment Success | `/payments/success` | 📋 Planned |
| 24 | Payments | Payment Failed | `/payments/failed` | 📋 Planned |
| 25 | Payments | Auto-Debit Setup | `/payments/auto-debit` | 📋 Planned |
| 26 | Payments | Disbursement Status | `/payments/disbursement/{loanId}` | 📋 Planned |
| 27 | Analytics | Upload Transaction Log | `/analytics/upload` | 📋 Planned |
| 28 | Analytics | Transaction Viewer | `/analytics/transactions` | 📋 Planned |
| 29 | Analytics | Smart Statement | `/analytics/statement` | 📋 Planned |
| 30 | Analytics | Income Analysis | `/analytics/income` | 📋 Planned |
| 31 | Analytics | Expense Analysis | `/analytics/expenses` | 📋 Planned |
| 32 | Analytics | Savings Analysis | `/analytics/savings` | 📋 Planned |
| 33 | AI | Credit Assessment | `/ai/credit-score` | 🔮 Future |
| 34 | AI | Loan Recommendations | `/ai/recommendations` | 🔮 Future |
| 35 | AI | Chatbot Widget | *(floating)* | 🔮 Future |
| 36 | AI | Chatbot Full Page | `/ai/chat` | 🔮 Future |
| 37 | AI | Financial Insights | `/ai/insights` | 🔮 Future |
| 38 | Profile | User Profile | `/profile` | 📋 Planned |
| 39 | Profile | Security Settings | `/settings/security` | 📋 Planned |
| 40 | Profile | Notification Prefs | `/settings/notifications` | 📋 Planned |
| 41 | Profile | Document Vault | `/profile/documents` | 📋 Planned |
| 42 | Admin | Admin Dashboard | `/admin` | 📋 Planned |
| 43 | Admin | Applications Queue | `/admin/applications` | 📋 Planned |
| 44 | Admin | Application Review | `/admin/applications/{id}` | 📋 Planned |
| 45 | Admin | User Management | `/admin/users` | 📋 Planned |
| 46 | Admin | AI Model Dashboard | `/admin/ai-dashboard` | 🔮 Future |
| 47 | Admin | Razorpay Reconciliation | `/admin/payments` | 📋 Planned |
| 48 | Admin | Log Analyzer Admin | `/admin/log-analysis` | 📋 Planned |

---

## Tech Stack Additions

| Component | Technology | Status |
|-----------|-----------|--------|
| Payments | Razorpay SDK (.NET) | 📋 Planned |
| AI / ML | ML.NET / Azure AI | 🔮 Future |
| Chatbot | OpenAI API / Semantic Kernel | 🔮 Future |
| CSV Parsing | CsvHelper | 📋 Planned |
| XLS Parsing | EPPlus | 📋 Planned |
| PDF Parsing | iTextSharp / PdfPig | 📋 Planned |
| Charts | MudBlazor Charts / Chart.js | 📋 Planned |
| File Storage | Azure Blob Storage / Local FS | 📋 Planned |

---

## Related Documentation

- [System Architecture Overview](SYSTEM_ARCHITECTURE_OVERVIEW.md) — Module architecture details
- [Frontend Screens Map](FRONTEND_SCREENS_MAP.md) — Full UX breakdown for all 48 screens
- [Architecture Guide](ARCHITECTURE.md) — Clean Architecture foundation
- [Development Guide](DEVELOPMENT_GUIDE.md) — How to add new entities and handlers

---

**Last Updated**: 2026-04-12  
**Maintained by**: Velocity Credit Development Team
