## 🎨 Complete Frontend Screen Map for Velocity Credit

Existing repo already has: `Login.razor`, `Register.razor`, `Products.razor`, `Index.razor`, `FetchData.razor`, and `Counter.razor` inside `Archu.Ui/Pages`. Below is the full set of screens you need, organized into **8 modules** with user-flow thinking.

---

### **MODULE 1: Authentication & Onboarding (Existing + Enhance)**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 1 | **Login** *(exists)* | `/login` | User login with email/password | Add "Forgot Password" link, social login option, remember me toggle |
| 2 | **Register** *(exists)* | `/register` | New user registration | Add phone/OTP verification step, progress stepper, T&C checkbox |
| 3 | **Forgot Password** | `/forgot-password` | Password reset request | Clean single-field form with email input, success confirmation |
| 4 | **Reset Password** | `/reset-password/{token}` | Set new password | Password strength meter, confirm password, success redirect |
| 5 | **Email Verification** | `/verify-email/{token}` | Confirm email address | Auto-verify on load, success/failure states |
| 6 | **KYC Onboarding** | `/onboarding/kyc` | Collect identity docs (PAN, Aadhaar, etc.) | Multi-step wizard: Personal Info → ID Upload → Address Proof → Selfie |

---

### **MODULE 2: User Dashboard (Home)**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 7 | **Dashboard Home** | `/dashboard` | Central hub after login | Card-based layout showing: Credit Score, Active Loans, Upcoming EMIs, Quick Actions |
| 8 | **Notifications Center** | `/notifications` | All alerts/updates | Grouped by type (Loan, Payment, AI Insights), read/unread states, mark all read |

**Dashboard Cards Include:**
- 💰 **Available Credit Limit** – Prominent display with a "Apply Now" CTA
- 📊 **Credit Health Score** – Circular gauge (AI-generated)
- 📅 **Next EMI Due** – Date, amount, one-click pay button
- 📈 **Monthly Financial Summary** – Mini bar chart (income vs. expenses)
- 🤖 **AI Insight Tip** – Rotating personalized tips ("You can save ₹2,000 by...")
- 💬 **Chat with AI Assistant** – Floating chatbot icon (bottom-right)

---

### **MODULE 3: Loan Application Journey (Core Flow)**

This is the most critical user flow — designed as a **multi-step wizard** with a top progress bar.

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 9 | **Loan Products Catalog** | `/loans` | Browse available loan types | Card grid: Personal, Business, Education, Emergency. Each card shows rate, tenure, max amount |
| 10 | **Loan Calculator** | `/loans/calculator` | Estimate EMI before applying | Interactive sliders for amount & tenure, real-time EMI calculation, comparison table |
| 11 | **Loan Application - Step 1** | `/loans/apply/personal-info` | Personal & employment details | Pre-fill from profile, inline validation, employment type toggle (Salaried/Self-employed/Business) |
| 12 | **Loan Application - Step 2** | `/loans/apply/financial-info` | Income, expenses, bank details | Monthly income, existing obligations, bank account (for Razorpay), optional bank statement upload |
| 13 | **Loan Application - Step 3** | `/loans/apply/documents` | Upload documents | Drag-and-drop upload zones: Salary Slips, Bank Statements, ID Proof, Address Proof. File preview & delete |
| 14 | **Loan Application - Step 4** | `/loans/apply/review` | Review & submit | Summary of all data, edit links per section, consent checkboxes, e-sign |
| 15 | **Application Submitted** | `/loans/apply/success` | Confirmation page | Application ID, expected timeline, track button, animated success check ✅ |

---

### **MODULE 4: Loan Management**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 16 | **My Loans (Active)** | `/my-loans` | List all loan applications & active loans | Tabs: Active / Pending / Closed. Status chips (Approved, Disbursed, Rejected, Under Review) |
| 17 | **Loan Detail** | `/my-loans/{loanId}` | Full loan details | Accordion sections: Summary, Repayment Schedule, Payment History, Documents, AI Assessment |
| 18 | **Repayment Schedule** | `/my-loans/{loanId}/schedule` | EMI breakdown table | Month-by-month table: EMI, Principal, Interest, Balance. Highlight overdue in red |
| 19 | **Loan Tracker** | `/my-loans/{loanId}/track` | Application status timeline | Vertical timeline: Applied → Under Review → AI Analysis → Approved → Disbursed → Active |

---

### **MODULE 5: Razorpay Payment Integration**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 20 | **Pay EMI** | `/payments/pay-emi/{loanId}` | One-click EMI payment | Shows current EMI amount, due date, late fee (if any). "Pay Now" triggers Razorpay checkout |
| 21 | **Payment Methods** | `/payments/methods` | Manage saved payment methods | List saved cards/UPI/bank accounts (via Razorpay), add new, set default, delete |
| 22 | **Payment History** | `/payments/history` | All payment transactions | Filterable table: Date, Amount, Loan, Status (Success/Failed/Pending), download receipt |
| 23 | **Payment Success** | `/payments/success` | Post-payment confirmation | Amount paid, transaction ID, loan balance remaining, download receipt, "Back to Dashboard" |
| 24 | **Payment Failed** | `/payments/failed` | Payment failure handling | Error reason, retry button, alternative payment methods, support contact |
| 25 | **Auto-Debit Setup** | `/payments/auto-debit` | Set up recurring Razorpay mandate | Explain benefits, choose bank/UPI, authorize via Razorpay subscription flow, manage active mandates |
| 26 | **Loan Disbursement Status** | `/payments/disbursement/{loanId}` | Track fund transfer to user | Shows: Approved Amount, Bank Details (masked), Transfer Status, Expected Date, UTR Number |

**Razorpay UX Flow:**
```
┌─────────────┐     ┌──────────────────┐     ┌─────────────────┐
│  Pay EMI     │────▶│  Razorpay Popup   │────▶│  Success/Fail   │
│  Screen      │     │  (UPI/Card/Bank)  │     │  Confirmation   │
└─────────────┘     └──────────────────┘     └─────────────────┘
                           │
                     ┌─────▼─────┐
                     │ Webhook    │ ← Server-side verification
                     │ Callback   │
                     └───────────┘
```

---

### **MODULE 6: Log Analyzer & Smart Financial Statement**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 27 | **Upload Transaction Log** | `/analytics/upload` | Upload bank statements / CSV logs | Drag-and-drop, supported formats badge (CSV, XLS, PDF), upload progress bar, sample file download |
| 28 | **Transaction Log Viewer** | `/analytics/transactions` | Parsed transaction table | Sortable/filterable data grid: Date, Description, Amount, Category (auto-tagged by AI), Type (Credit/Debit) |
| 29 | **Smart Financial Statement** | `/analytics/statement` | AI-generated financial report | Visual dashboard with: Income Summary (pie), Expense Categories (bar), Monthly Trend (line), Savings Rate |
| 30 | **Income Analysis** | `/analytics/income` | Deep-dive income breakdown | Sources pie chart, monthly income trend, income stability score (AI), projected income |
| 31 | **Expense Analysis** | `/analytics/expenses` | Categorized expense breakdown | Category-wise: Rent, Food, EMIs, Shopping, etc. Month-over-month comparison, budget vs actual |
| 32 | **Savings Analysis** | `/analytics/savings` | Savings insights | Monthly savings trend, savings-to-income ratio, AI recommendations for saving more |

---

### **MODULE 7: AI Features**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 33 | **AI Credit Assessment** | `/ai/credit-score` | AI-generated credit worthiness | Gauge chart score, risk factors, improvement suggestions, comparison with average applicants |
| 34 | **AI Loan Recommendation** | `/ai/recommendations` | Personalized loan suggestions | Based on financial analysis: recommended amount, tenure, interest rate, approval probability % |
| 35 | **AI Chatbot** | *(Floating Widget)* | Conversational assistant | Bottom-right floating icon, opens slide-in panel. Supports: FAQ, loan status check, payment help, financial tips |
| 36 | **AI Chatbot Full Page** | `/ai/chat` | Extended chat interface | Full-screen chat with history, suggested questions, file sharing, escalate-to-human option |
| 37 | **AI Financial Insights** | `/ai/insights` | Proactive AI-generated insights | Card-based feed: "Your spending increased 20%", "You qualify for a lower rate", "EMI reminder" |

---

### **MODULE 8: User Profile & Settings**

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 38 | **Profile** | `/profile` | View/edit personal information | Avatar upload, editable fields, KYC status badge, linked bank accounts |
| 39 | **Security Settings** | `/settings/security` | Password, 2FA, sessions | Change password, enable/disable 2FA, active sessions list with revoke option |
| 40 | **Notification Preferences** | `/settings/notifications` | Manage alert preferences | Toggle switches: Email, SMS, Push for each event type (Payment Due, Loan Update, AI Tips) |
| 41 | **Documents Vault** | `/profile/documents` | All uploaded documents | Categorized grid: ID Proofs, Financial Docs, Loan Agreements. Preview, download, re-upload |

---

### **MODULE 9: Admin Panel** (`Archu.AdminApi` already exists)

| # | Screen | Route | Purpose | UX Notes |
|---|--------|-------|---------|----------|
| 42 | **Admin Dashboard** | `/admin` | Overview metrics | Total users, active loans, disbursement volume, default rate, revenue charts |
| 43 | **Loan Applications Queue** | `/admin/applications` | Review pending applications | Table with filters: Status, Date, Amount, Risk Score. Click to review |
| 44 | **Application Review** | `/admin/applications/{id}` | Approve/reject loan | Side-by-side: Applicant Info + AI Assessment + Documents. Approve/Reject/Request More Info buttons |
| 45 | **User Management** | `/admin/users` | Manage all users | Searchable table: Name, Email, KYC Status, Active Loans, Risk Level |
| 46 | **AI Model Dashboard** | `/admin/ai-dashboard` | Monitor AI performance | Model accuracy, approval rate, default prediction accuracy, retraining status |
| 47 | **Razorpay Reconciliation** | `/admin/payments` | Payment reconciliation | Match payments with EMIs, flag mismatches, refund management, settlement reports |
| 48 | **Log Analyzer Admin** | `/admin/log-analysis` | System-wide financial log analysis | Aggregate insights across all users, fraud detection flags, anomaly alerts |

---

## 🗺️ Complete User Flow Diagram

```
                                    ┌─────────────────┐
                                    │   Landing Page   │
                                    │   (Index.razor)  │
                                    └────────┬────────┘
                                             │
                              ┌──────────────┼──────────────┐
                              ▼              ▼              ▼
                        ┌──────────┐  ┌──────────┐  ┌──────────────┐
                        │  Login   │  │ Register │  │ Loan         │
                        │          │  │          │  │ Calculator   │
                        └────┬─────┘  └────┬─────┘  └──────────────┘
                             │             │
                             │    ┌────────▼────────┐
                             │    │  KYC Onboarding  │
                             │    └────────┬────────┘
                             │             │
                             └──────┬──────┘
                                    ▼
                        ┌───────────────────────┐
                        │      DASHBOARD        │
                        │  ┌──────┬──────┬────┐ │
                        │  │Credit│Active│Next │ │
                        │  │Score │Loans │EMI  │ │
                        │  └──────┴──────┴────┘ │
                        └───┬──────┬──────┬─────┘
                            │      │      │
              ┌─────────────┤      │      ├──────────────┐
              ▼             ▼      ▼      ▼              ▼
        ┌──────────┐  ┌─────────┐  ┌──────────┐  ┌───────────┐
        │  Apply   │  │   My    │  │ Analytics│  │    AI     │
        │  Loan    │  │  Loans  │  │ & Logs   │  │ Features  │
        │ (Wizard) │  │         │  │          │  │           │
        └────┬─────┘  └────┬────┘  └────┬─────┘  └─────┬─────┘
             │              │            │              │
             ▼              ▼            ▼              ▼
        ┌──────────┐  ┌─────────┐  ┌──────────┐  ┌───────────┐
        │Razorpay  │  │Pay EMI  │  │ Smart    │  │AI Chatbot │
        │Disburse  │  │(Razor-  │  │Statement │  │           │
        │          │  │ pay)    │  │          │  │           │
        └──────────┘  └─────────┘  └──────────┘  └───────────┘
```

---

## 📐 Razorpay Integration – Smooth UX Checklist

For a **seamless payment experience**, here's how Razorpay should be woven into each touchpoint:

| Touchpoint | Razorpay Feature | UX Detail |
|------------|-----------------|-----------|
| **EMI Payment** | Razorpay Checkout (Standard) | Pre-fill amount, user email, phone. Open as overlay popup, not redirect |
| **Auto-Debit** | Razorpay Subscriptions API | User authorizes once via e-mandate. Show "Autopay Active ✅" badge |
| **Loan Disbursement** | Razorpay Route / Fund Transfer | Admin triggers, user sees status in real-time with UTR tracking |
| **Payment Retry** | Razorpay Retry Logic | Auto-retry failed UPI. Show clear error message with "Try Another Method" |
| **Refund** | Razorpay Refunds API | Admin-initiated, user sees "Refund Processed" notification |
| **Receipts** | Razorpay Invoices | Auto-generate downloadable PDF receipt for every payment |
| **Webhook Handling** | Server-side callback | Verify `payment.captured`, update loan status, send SMS/email confirmation |

---

## 📊 Summary Count

| Module | Screens | Priority |
|--------|---------|----------|
| Authentication & Onboarding | 6 | 🔴 Critical |
| Dashboard | 2 | 🔴 Critical |
| Loan Application Journey | 7 | 🔴 Critical |
| Loan Management | 4 | 🔴 Critical |
| Razorpay Payments | 7 | 🔴 Critical |
| Log Analyzer & Smart Statement | 6 | 🟡 High |
| AI Features | 5 | 🟡 High |
| Profile & Settings | 4 | 🟢 Medium |
| Admin Panel | 7 | 🟡 High |
| **TOTAL** | **48 screens** | |
